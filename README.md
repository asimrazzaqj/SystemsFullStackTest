
A minimal ordering and payments API built with .NET 8, implementing Clean Architecture

Architecture Layers

Domain: Core business entities and business rules.no dependencies on other layers.
Application: Use cases, commands, queries, DTOs, and application services. Depends only on Domain.
Infrastructure: Data access (EF), repository implementations, and external service integrations. Depends on Domain and Application.
API: Controllers, middleware, and application startup. Depends on Application and Infrastructure.

Design Decisions(Why?)
1. CQRS with MediatR: Separates read and write operations for better scalability, testong and maintainability.
2. Repository Pattern: Abstracts data access, making it easier to test and swap implementations.
3. Unit of Work: Ensures transactional consistency across multiple repository operations.
4. Domain-Driven Design: Business logic encapsulated in domain.
5. SQLite Database: Chosen for simplicity and portability.


Future aspects

1. Optimistic Concurrency: Add concurrency tokens to prevent race conditions on stock and wallet updates.
2.Outbox Pattern: Implement transactional outbox for reliable event publishing to downstream systems (POS integration).
5. API Versioning: Implement API versioning strategy for backward compatibility.
6. Rate Limiting: Add rate limiting to prevent abuse
7. Caching: Implement caching for frequently accessed data (canteen schedules, menu items).
8. Background Jobs(schedulers): Add background job processing for order fulfilment notifications and stock alerts
9. Timezone Handling: Proper timezone handling for Sydney/Australia timezone for cutoff times.
10. Refund Processing: Implement refund workflow for cancelled orders.


How to Run Locally?

require
- .NET 8 SDK
- Visual Studio 2022, VS Code, or Rider

-Setup

1. Clone the repository or extract the ZIP file.
2. dotnet restore
3. dotnet build
4. dotnet run
5. The API runing at:
    HTTP: `http://localhost:5244`
    Swagger UI: `https://localhost:7244/swagger`

Running Tests

Run all tests: dotnet test


Configuration

Database connection string can be configured in `appsettings.json`:


