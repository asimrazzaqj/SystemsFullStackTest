using Application.Commands;
using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Persistence;
using Domain.Entities;
using Domain.Exceptions;
using MediatR;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Application.Handlers;

public class CreateOrderCommandHandler : IRequestHandler<CreateOrderCommand, OrderDto>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IParentRepository _parentRepository;
    private readonly IRepository<Student> _studentRepository;
    private readonly IRepository<Canteen> _canteenRepository;
    private readonly IRepository<MenuItem> _menuItemRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IIdempotencyRepository _idempotencyStore;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly Domain.Services.IOrderValidationService _validationService;
    private readonly Domain.Services.ITimeZoneService _timeZoneService;
    private readonly ILogger<CreateOrderCommandHandler> _logger;
    private static readonly TimeSpan IdempotencyWindow = TimeSpan.FromHours(24);

    public CreateOrderCommandHandler(
        IOrderRepository orderRepository,
        IParentRepository parentRepository,
        IRepository<Student> studentRepository,
        IRepository<Canteen> canteenRepository,
        IRepository<MenuItem> menuItemRepository,
        IUnitOfWork unitOfWork,
        IIdempotencyRepository idempotencyStore,
        IDateTimeProvider dateTimeProvider,
        Domain.Services.IOrderValidationService validationService,
        Domain.Services.ITimeZoneService timeZoneService,
        ILogger<CreateOrderCommandHandler> logger)
    {
        _orderRepository = orderRepository;
        _parentRepository = parentRepository;
        _studentRepository = studentRepository;
        _canteenRepository = canteenRepository;
        _menuItemRepository = menuItemRepository;
        _unitOfWork = unitOfWork;
        _idempotencyStore = idempotencyStore;
        _dateTimeProvider = dateTimeProvider;
        _validationService = validationService;
        _timeZoneService = timeZoneService;
        _logger = logger;
    }

    public async Task<OrderDto> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Creating order for ParentId: {ParentId}, StudentId: {StudentId}, CanteenId: {CanteenId}",
            request.Order.ParentId, request.Order.StudentId, request.Order.CanteenId);

        if (!string.IsNullOrEmpty(request.IdempotencyKey))
        {
            var requestHash = ComputeRequestHash(request.Order);
            var existing = await _idempotencyStore.GetAsync(request.IdempotencyKey, cancellationToken);

            if (existing != null)
            {
                var isExpired = _dateTimeProvider.UtcNow - existing.CreatedAtUtc > IdempotencyWindow;
                if (!isExpired)
                {
                    if (!CryptographicEquals(existing.RequestHash, requestHash))
                        throw new OrderValidationException("Idempotency-Key has already been used with a different request");

                    var existingOrder = await _orderRepository.GetByIdAsync(existing.OrderId, cancellationToken);
                    if (existingOrder != null)
                    {
                        _logger.LogInformation("Idempotent request detected. Returning existing order {OrderId}", existingOrder.Id);
                        return MapToDto(existingOrder);
                    }
                }
                else
                {
                    // Allow reuse after window by removing old entry.
                    await _idempotencyStore.TryRemoveAsync(request.IdempotencyKey, cancellationToken);
                }
            }
        }

        await _unitOfWork.BeginTransactionAsync(cancellationToken);

        try
        {
            var parent = await _parentRepository.GetByIdAsync(request.Order.ParentId, cancellationToken);
            if (parent == null)
                throw new OrderValidationException($"Parent with id {request.Order.ParentId} not found");

            var student = await _studentRepository.GetByIdAsync(request.Order.StudentId, cancellationToken);
            if (student == null)
                throw new OrderValidationException($"Student with id {request.Order.StudentId} not found");

            var canteen = await _canteenRepository.GetByIdAsync(request.Order.CanteenId, cancellationToken);
            if (canteen == null)
                throw new OrderValidationException($"Canteen with id {request.Order.CanteenId} not found");

            var fulfilmentDate = request.Order.FulfilmentDate.Date;

            var orderItems = new List<OrderItem>();
            decimal totalAmount = 0;

            foreach (var itemDto in request.Order.Items)
            {
                var menuItem = await _menuItemRepository.GetByIdAsync(itemDto.MenuItemId, cancellationToken);
                if (menuItem == null)
                    throw new OrderValidationException($"MenuItem with id {itemDto.MenuItemId} not found");

                
                var itemTotal = menuItem.Price * itemDto.Quantity;
                _logger.LogInformation("Adding menu item {MenuItemId} qty {Quantity} price {Price} total {ItemTotal}",
                    menuItem.Id, itemDto.Quantity, menuItem.Price, itemTotal);
                totalAmount += itemTotal;

                orderItems.Add(new OrderItem
                {
                    Id = Guid.NewGuid(),
                    MenuItemId = menuItem.Id,
                    MenuItem = menuItem,
                    Quantity = itemDto.Quantity,
                    UnitPrice = menuItem.Price
                });
            }

            if (parent.WalletBalance < totalAmount)
                throw new OrderValidationException($"Insufficient wallet balance. Required: {totalAmount}, Available: {parent.WalletBalance}");

            if (!string.IsNullOrEmpty(request.IdempotencyKey))
            {
                var createdAtUtc = _dateTimeProvider.UtcNow;
                var requestHash = ComputeRequestHash(request.Order);
                var orderId = Guid.NewGuid();

                var inserted = await _idempotencyStore.TryInsertAsync(
                    new IdempotencyEntry(request.IdempotencyKey, requestHash, orderId, createdAtUtc),
                    cancellationToken);

                if (!inserted)
                {
                    var existing = await _idempotencyStore.GetAsync(request.IdempotencyKey, cancellationToken);
                    if (existing != null && _dateTimeProvider.UtcNow - existing.CreatedAtUtc <= IdempotencyWindow)
                    {
                        if (!CryptographicEquals(existing.RequestHash, requestHash))
                            throw new OrderValidationException("Idempotency-Key has already been used with a different request");

                        var existingOrder = await _orderRepository.GetByIdAsync(existing.OrderId, cancellationToken);
                        if (existingOrder != null)
                            return MapToDto(existingOrder);
                    }

                    throw new OrderValidationException("Unable to process idempotent request at this time. Please retry.");
                }

                var newOrder = Order.Create(orderId, parent, student, canteen, fulfilmentDate, orderItems, totalAmount, _dateTimeProvider.UtcNow, _validationService, _timeZoneService);
                await _orderRepository.AddAsync(newOrder, cancellationToken);
                try
                {
                    await _unitOfWork.SaveChangesAsync(cancellationToken);
                }
                catch (ConcurrencyException)
                {
                    throw new OrderValidationException("Order could not be completed due to a concurrent update. Please retry.");
                }
                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                _logger.LogInformation("Order {OrderId} created successfully. Total: {TotalAmount}", newOrder.Id, totalAmount);
                return MapToDto(newOrder);
            }

            var order = Order.Create(
                Guid.NewGuid(),
                parent,
                student,
                canteen,
                fulfilmentDate,
                orderItems,
                totalAmount,
                _dateTimeProvider.UtcNow,
                _validationService,
                _timeZoneService);

            await _orderRepository.AddAsync(order, cancellationToken);
            try
            {
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
            catch (ConcurrencyException)
            {
                throw new OrderValidationException("Order could not be completed due to a concurrent update. Please retry.");
            }
            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            _logger.LogInformation("Order {OrderId} created successfully. Total: {TotalAmount}", order.Id, totalAmount);

            return MapToDto(order);
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            throw;
        }
    }

    
    private static string ComputeRequestHash(CreateOrderDto dto)
    {
        var normalized = new
        {
            dto.ParentId,
            dto.StudentId,
            dto.CanteenId,
            FulfilmentDate = dto.FulfilmentDate.Date,
            Items = dto.Items
                .OrderBy(i => i.MenuItemId)
                .Select(i => new { i.MenuItemId, i.Quantity })
                .ToArray()
        };

        var json = JsonSerializer.Serialize(normalized, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(bytes);
    }

    private static bool CryptographicEquals(string a, string b)
    {
        var aBytes = Encoding.UTF8.GetBytes(a);
        var bBytes = Encoding.UTF8.GetBytes(b);
        return CryptographicOperations.FixedTimeEquals(aBytes, bBytes);
    }

    
    private static OrderDto MapToDto(Order order)
    {
        return new OrderDto
        {
            Id = order.Id,
            ParentId = order.ParentId,
            StudentId = order.StudentId,
            CanteenId = order.CanteenId,
            FulfilmentDate = order.FulfilmentDate,
            CreatedAt = order.CreatedAt,
            Status = order.Status.ToString(),
            TotalAmount = order.TotalAmount,
            Items = order.Items.Select(item => new OrderItemDetailDto
            {
                MenuItemId = item.MenuItemId,
                MenuItemName = item.MenuItem.Name,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice
            }).ToList()
        };
    }
}

