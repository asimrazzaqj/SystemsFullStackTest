using Domain.Services;

namespace Domain.Entities;

public enum OrderStatus
{
    Placed,
    Confirmed,
    Fulfilled,
    Cancelled
}

public class Order
{
    public Guid Id { get; set; }
    public Guid ParentId { get; set; }
    public Parent Parent { get; set; } = null!;
    public Guid StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public Guid CanteenId { get; set; }
    public Canteen Canteen { get; set; } = null!;
    public DateTime FulfilmentDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public OrderStatus Status { get; set; }
    public decimal TotalAmount { get; set; }
    
    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
    
    public void Confirm()
    {
        if (Status != OrderStatus.Placed)
            throw new InvalidOperationException("Only placed orders can be confirmed");
        
        Status = OrderStatus.Confirmed;
    }
    
    public decimal CalculateTotal()
    {
        return Items.Sum(item => item.Quantity * item.UnitPrice);
    }
    
    public static Order Create(
        Guid orderId,
        Parent parent,
        Student student,
        Canteen canteen,
        DateTime fulfilmentDate,
        List<OrderItem> orderItems,
        decimal totalAmount,
        DateTime createdAt,
        IOrderValidationService validationService,
        ITimeZoneService timeZoneService)
    {
        var menuItems = orderItems.Select(i => i.MenuItem).ToList();
        var sydneyNow = timeZoneService.GetSydneyTime(createdAt);
        
        validationService.ValidateOrderCreation(parent, student, canteen, menuItems, fulfilmentDate, sydneyNow);

        // Validate stock with actual quantities
        foreach (var orderItem in orderItems)
        {
            if (!orderItem.MenuItem.IsInStock(orderItem.Quantity))
            {
                throw new OrderValidationException($"Insufficient stock for menu item {orderItem.MenuItem.Name}");
            }
        }

        var order = new Order
        {
            Id = orderId,
            ParentId = parent.Id,
            Parent = parent,
            StudentId = student.Id,
            Student = student,
            CanteenId = canteen.Id,
            Canteen = canteen,
            FulfilmentDate = fulfilmentDate,
            CreatedAt = createdAt,
            Status = OrderStatus.Placed,
            TotalAmount = totalAmount,
            Items = orderItems
        };

        foreach (var item in orderItems)
        {
            item.OrderId = order.Id;
            item.Order = order;
            item.MenuItem.DecrementStock(item.Quantity);
        }

        parent.DebitWallet(totalAmount);
        order.Confirm();

        return order;
    }
}

public class OrderItem
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public Guid MenuItemId { get; set; }
    public MenuItem MenuItem { get; set; } = null!;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

