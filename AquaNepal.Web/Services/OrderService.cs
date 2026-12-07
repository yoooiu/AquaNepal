using AquaNepal.Web.Data;
using AquaNepal.Web.Models;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Cart;
using AquaNepal.Web.Models.ViewModels.Orders;
using AquaNepal.Web.Models.ViewModels.Products;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Web.Services;

public class OrderService : IOrderService
{
    private const int DefaultPageSize = 10;
    private const int MaxPageSize = 100;

    private readonly ApplicationDbContext _db;
    private readonly OrderSettings _settings;

    public OrderService(ApplicationDbContext db, Microsoft.Extensions.Options.IOptions<OrderSettings> settings)
    {
        _db = db;
        _settings = settings.Value;
    }

    // -----------------------------------------------------------------------
    // Public ordering
    // -----------------------------------------------------------------------

    public async Task<OrderResult> PlaceOrderAsync(string productSlug, OrderFormViewModel form)
    {
        // Load and validate inside a transaction so two simultaneous requests
        // cannot both pass the stock check and oversell the shelf.
        await using var transaction = await _db.Database.BeginTransactionAsync();

        var product = await _db.Products
            .FirstOrDefaultAsync(entry => entry.Slug == productSlug && entry.IsActive);

        if (product is null)
        {
            return OrderResult.Fail("That product is no longer available.");
        }

        var errors = new List<string>();

        if (!PhoneNumberNormalizer.TryNormalize(form.PhoneNumber, out var phone, out var phoneError))
        {
            errors.Add(phoneError);
        }

        if (form.Quantity < 1 || form.Quantity > product.StockQuantity)
        {
            errors.Add(product.StockQuantity == 0
                ? $"{product.Name} is out of stock. Call us and we will let you know when more arrives."
                : $"Only {product.StockQuantity} unit(s) of {product.Name} are available.");
        }

        AddDeliveryErrors(errors, form);

        if (errors.Count > 0)
        {
            return OrderResult.Fail(errors);
        }

        var customer = await GetOrCreateCustomerAsync(phone.Comparison, phone.Display, form);

        var subtotal = product.Price * form.Quantity;
        var deliveryFee = form.Fulfilment == FulfilmentMethod.Delivery
            ? _settings.DeliveryFeeFor(subtotal)
            : 0m;
        var total = subtotal + deliveryFee;
        var createdAt = DateTime.UtcNow;

        var order = new Order
        {
            ReferenceNumber = await GenerateReferenceAsync(),
            Customer = customer,
            Status = OrderStatus.Pending,
            Fulfilment = form.Fulfilment,
            Address = form.Fulfilment == FulfilmentMethod.Delivery ? form.Address!.Trim() : null,
            Notes = Trimmed(form.Notes),
            Total = subtotal,
            DeliveryFee = deliveryFee,
            PaymentMethod = form.PaymentMethod,
            CreatedAt = createdAt,
            Items =
            {
                new OrderItem
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    UnitPrice = product.Price,
                    Quantity = form.Quantity,
                    LineTotal = subtotal
                }
            },
            StatusHistory =
            {
                new OrderStatusHistory
                {
                    Status = OrderStatus.Pending,
                    Note = "Order placed.",
                    ChangedAt = createdAt
                }
            }
        };

        _db.Orders.Add(order);

        try
        {
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return OrderResult.Fail("Stock changed while placing your order. Please try again.");
        }

        return OrderResult.Ok(new OrderReceivedViewModel
        {
            ReferenceNumber = order.ReferenceNumber,
            CustomerName = customer.FullName,
            ProductName = product.Name,
            Quantity = form.Quantity,
            Subtotal = subtotal,
            DeliveryFee = deliveryFee,
            Total = total,
            Fulfilment = order.Fulfilment,
            PaymentMethod = order.PaymentMethod,
            Address = order.Address
        });
    }

    public async Task<OrderResult> PlaceOrderFromCartAsync(OrderFormViewModel form, IReadOnlyList<CartLine> lines)
    {
        if (lines is null || lines.Count == 0)
        {
            return OrderResult.Fail("Your cart is empty.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();

        var productIds = lines.Select(line => line.ProductId).Distinct().ToList();
        var products = await _db.Products
            .Where(product => productIds.Contains(product.Id) && product.IsActive)
            .ToDictionaryAsync(product => product.Id);

        var errors = new List<string>();

        if (!PhoneNumberNormalizer.TryNormalize(form.PhoneNumber, out var phone, out var phoneError))
        {
            errors.Add(phoneError);
        }

        AddDeliveryErrors(errors, form);

        var orderItems = new List<OrderItem>();
        decimal total = 0m;

        foreach (var line in lines)
        {
            if (!products.TryGetValue(line.ProductId, out var product))
            {
                errors.Add("One of the products in your cart is no longer available.");
                continue;
            }

            if (line.Quantity < 1)
            {
                errors.Add($"Choose a quantity of at least 1 for {product.Name}.");
                continue;
            }

            if (line.Quantity > product.StockQuantity)
            {
                errors.Add(product.StockQuantity == 0
                    ? $"{product.Name} is out of stock."
                    : $"Only {product.StockQuantity} unit(s) of {product.Name} are available.");
                continue;
            }

            var lineTotal = product.Price * line.Quantity;
            total += lineTotal;

            orderItems.Add(new OrderItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                UnitPrice = product.Price,
                Quantity = line.Quantity,
                LineTotal = lineTotal
            });
        }

        if (errors.Count > 0)
        {
            return OrderResult.Fail(errors);
        }

        var customer = await GetOrCreateCustomerAsync(phone.Comparison, phone.Display, form);

        var subtotal = total;
        var deliveryFee = form.Fulfilment == FulfilmentMethod.Delivery
            ? _settings.DeliveryFeeFor(subtotal)
            : 0m;
        total += deliveryFee;
        var createdAt = DateTime.UtcNow;

        var order = new Order
        {
            ReferenceNumber = await GenerateReferenceAsync(),
            Customer = customer,
            Status = OrderStatus.Pending,
            Fulfilment = form.Fulfilment,
            Address = form.Fulfilment == FulfilmentMethod.Delivery ? form.Address!.Trim() : null,
            Notes = Trimmed(form.Notes),
            Total = subtotal,
            DeliveryFee = deliveryFee,
            PaymentMethod = form.PaymentMethod,
            CreatedAt = createdAt,
            Items = orderItems,
            StatusHistory =
            {
                new OrderStatusHistory
                {
                    Status = OrderStatus.Pending,
                    Note = "Order placed.",
                    ChangedAt = createdAt
                }
            }
        };

        _db.Orders.Add(order);

        try
        {
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return OrderResult.Fail("Stock changed while placing your order. Please try again.");
        }

        var firstName = orderItems.FirstOrDefault()?.ProductName ?? "your order";

        return OrderResult.Ok(new OrderReceivedViewModel
        {
            ReferenceNumber = order.ReferenceNumber,
            CustomerName = customer.FullName,
            ProductName = orderItems.Count == 1
                ? firstName
                : $"{orderItems.Count} products",
            Quantity = orderItems.Sum(item => item.Quantity),
            Subtotal = subtotal,
            DeliveryFee = deliveryFee,
            Total = total,
            Fulfilment = order.Fulfilment,
            PaymentMethod = order.PaymentMethod,
            Address = order.Address
        });
    }

    public async Task<OrderReceivedViewModel?> GetReceivedAsync(string referenceNumber)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(entry => entry.Customer)
            .Include(entry => entry.Items)
            .FirstOrDefaultAsync(entry => entry.ReferenceNumber == referenceNumber);

        if (order is null)
        {
            return null;
        }

        var item = order.Items.OrderBy(line => line.Id).First();

        return new OrderReceivedViewModel
        {
            ReferenceNumber = order.ReferenceNumber,
            CustomerName = order.Customer!.FullName,
            ProductName = item.ProductName,
            Quantity = item.Quantity,
            Subtotal = order.Total,
            DeliveryFee = order.DeliveryFee,
            Total = order.Total + order.DeliveryFee,
            Fulfilment = order.Fulfilment,
            PaymentMethod = order.PaymentMethod,
            Address = order.Address
        };
    }

    public async Task<TrackedOrderViewModel?> TrackAsync(string referenceNumber, string phoneNumber)
    {
        if (!PhoneNumberNormalizer.TryNormalize(phoneNumber, out var phone, out _))
        {
            return null;
        }

        var reference = referenceNumber.Trim();

        return await _db.Orders
            .AsNoTracking()
            .Where(order => order.ReferenceNumber == reference &&
                            order.Customer!.PhoneNormalized == phone.Comparison)
            .Select(order => new TrackedOrderViewModel
            {
                ReferenceNumber = order.ReferenceNumber,
                CustomerName = order.Customer!.FullName,
                Status = order.Status,
                Fulfilment = order.Fulfilment,
                Address = order.Address,
                PaymentMethod = order.PaymentMethod,
                IsPaid = order.IsPaid,
                Subtotal = order.Total,
                DeliveryFee = order.DeliveryFee,
                Total = order.Total + order.DeliveryFee,
                CreatedAt = order.CreatedAt,
                Items = order.Items
                    .OrderBy(item => item.Id)
                    .Select(item => new OrderItemViewModel
                    {
                        ProductName = item.ProductName,
                        Quantity = item.Quantity,
                        UnitPrice = item.UnitPrice,
                        LineTotal = item.LineTotal
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync();
    }

    public async Task<ServiceResult> SetPaidAsync(int id, bool isPaid)
    {
        var order = await _db.Orders.FirstOrDefaultAsync(entry => entry.Id == id);

        if (order is null)
        {
            return ServiceResult.Fail("That order no longer exists.");
        }

        order.IsPaid = isPaid;
        order.PaidAt = isPaid ? DateTime.UtcNow : null;
        order.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return ServiceResult.Ok(isPaid
            ? $"Order {order.ReferenceNumber} is marked as paid."
            : $"Order {order.ReferenceNumber} is marked as unpaid.");
    }

    // -----------------------------------------------------------------------
    // Back office
    // -----------------------------------------------------------------------

    public async Task<OrderListViewModel> SearchAsync(OrderFilter filter)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, MaxPageSize);
        var scope = (filter.Scope ?? "open").Trim().ToLowerInvariant();

        var orders = _db.Orders.AsNoTracking();

        orders = scope switch
        {
            "all" => orders,
            "completed" or "delivered" => orders.Where(order => order.Status == OrderStatus.Delivered),
            "processing" => orders.Where(order => order.Status == OrderStatus.Processing),
            "cancelled" => orders.Where(order => order.Status == OrderStatus.Cancelled),
            _ => orders.Where(order => order.Status == OrderStatus.Pending ||
                                       order.Status == OrderStatus.Confirmed ||
                                       order.Status == OrderStatus.Processing)
        };

        var term = filter.Query?.Trim();

        if (!string.IsNullOrWhiteSpace(term))
        {
            var phoneKey = PhoneNumberNormalizer.TryNormalize(term, out var normalizedPhone, out _)
                ? normalizedPhone.Comparison
                : null;

            orders = orders.Where(order =>
                order.ReferenceNumber.Contains(term) ||
                order.Customer!.FullName.Contains(term) ||
                order.Customer.PhoneNumber.Contains(term) ||
                (phoneKey != null && order.Customer.PhoneNormalized.Contains(phoneKey)));
        }

        var total = await orders.CountAsync();

        var rows = await orders
            .OrderByDescending(order => order.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(order => new OrderListItemViewModel
            {
                Id = order.Id,
                ReferenceNumber = order.ReferenceNumber,
                CustomerName = order.Customer!.FullName,
                CustomerPhone = order.Customer.PhoneNumber,
                Status = order.Status,
                Fulfilment = order.Fulfilment,
                Total = order.Total + order.DeliveryFee,
                ItemCount = order.Items.Count,
                CreatedAt = order.CreatedAt
            })
            .ToListAsync();

        return new OrderListViewModel
        {
            Orders = rows,
            Filter = new OrderFilter
            {
                Query = term,
                Scope = scope,
                Page = page,
                PageSize = pageSize
            },
            TotalCount = total,
            PendingCount = await _db.Orders.CountAsync(order => order.Status == OrderStatus.Pending)
        };
    }

    public async Task<OrderDetailsViewModel?> GetDetailsAsync(int id)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Where(entry => entry.Id == id)
            .Select(entry => new OrderDetailsViewModel
            {
                Id = entry.Id,
                ReferenceNumber = entry.ReferenceNumber,
                CustomerId = entry.CustomerId,
                CustomerName = entry.Customer!.FullName,
                CustomerPhone = entry.Customer.PhoneNumber,
                CustomerEmail = entry.Customer.Email,
                CustomerCity = entry.Customer.City,
                Status = entry.Status,
                Fulfilment = entry.Fulfilment,
                Address = entry.Address,
                Notes = entry.Notes,
                Subtotal = entry.Total,
                DeliveryFee = entry.DeliveryFee,
                Total = entry.Total + entry.DeliveryFee,
                PaymentMethod = entry.PaymentMethod,
                IsPaid = entry.IsPaid,
                PaidAt = entry.PaidAt,
                CreatedAt = entry.CreatedAt,
                UpdatedAt = entry.UpdatedAt,
                Items = entry.Items
                    .OrderBy(item => item.Id)
                    .Select(item => new OrderItemViewModel
                    {
                        ProductName = item.ProductName,
                        Quantity = item.Quantity,
                        UnitPrice = item.UnitPrice,
                        LineTotal = item.LineTotal
                    })
                    .ToList(),
                History = entry.StatusHistory
                    .OrderBy(history => history.ChangedAt)
                    .ThenBy(history => history.Id)
                    .Select(history => new OrderStatusHistoryViewModel
                    {
                        Status = history.Status,
                        Note = history.Note,
                        ChangedAt = history.ChangedAt,
                        ChangedByName = history.ChangedByName
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync();

        return order;
    }

    public async Task<ServiceResult> ChangeStatusAsync(
        int id,
        OrderStatus status,
        string? userId,
        string? note = null,
        string? changedByName = null)
    {
        var statusNote = Trimmed(note);

        if (statusNote?.Length > 500)
        {
            return ServiceResult.Fail("The status note must be 500 characters or fewer.");
        }

        var order = await _db.Orders
            .Include(entry => entry.Items)
            .FirstOrDefaultAsync(entry => entry.Id == id);

        if (order is null)
        {
            return ServiceResult.Fail("That order no longer exists.");
        }

        if (order.Status == status)
        {
            return ServiceResult.Ok(
                $"Order {order.ReferenceNumber} is already {OrderStatusRules.Label(status).ToLowerInvariant()}.");
        }

        if (!OrderStatusRules.CanTransition(order.Status, status))
        {
            return ServiceResult.Fail(
                $"A {OrderStatusRules.Label(order.Status).ToLowerInvariant()} order cannot be marked as " +
                $"{OrderStatusRules.Label(status).ToLowerInvariant()}.");
        }

        var movesStock = status == OrderStatus.Confirmed ||
                         (status == OrderStatus.Cancelled && OrderStatusRules.HoldsStock(order.Status));

        var products = new Dictionary<int, Product>();

        if (movesStock)
        {
            var productIds = order.Items.Select(item => item.ProductId).Distinct().ToList();

            products = await _db.Products
                .Where(product => productIds.Contains(product.Id))
                .ToDictionaryAsync(product => product.Id);
        }

        if (status == OrderStatus.Confirmed)
        {
            foreach (var item in order.Items)
            {
                var product = products[item.ProductId];

                if (product.StockQuantity < item.Quantity)
                {
                    return ServiceResult.Fail(
                        $"Only {product.StockQuantity} unit(s) of {item.ProductName} are in stock, " +
                        $"but this order needs {item.Quantity}.");
                }
            }

            foreach (var item in order.Items)
            {
                var product = products[item.ProductId];

                product.StockQuantity -= item.Quantity;
                product.UpdatedAt = DateTime.UtcNow;

                _db.StockMovements.Add(new StockMovement
                {
                    ProductId = product.Id,
                    Type = StockMovementType.Sale,
                    Quantity = item.Quantity,
                    Reference = order.ReferenceNumber,
                    Note = $"Sold on order {order.ReferenceNumber}",
                    CreatedByUserId = userId,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }
        else if (movesStock)
        {
            foreach (var item in order.Items)
            {
                var product = products[item.ProductId];

                product.StockQuantity += item.Quantity;
                product.UpdatedAt = DateTime.UtcNow;

                _db.StockMovements.Add(new StockMovement
                {
                    ProductId = product.Id,
                    Type = StockMovementType.Adjustment,
                    Quantity = item.Quantity,
                    Reference = order.ReferenceNumber,
                    Note = $"Order {order.ReferenceNumber} cancelled, stock restored",
                    CreatedByUserId = userId,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        var changedAt = DateTime.UtcNow;
        order.Status = status;
        order.UpdatedAt = changedAt;

        _db.OrderStatusHistoryEntries.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            Status = status,
            Note = statusNote,
            ChangedAt = changedAt,
            ChangedByUserId = userId,
            ChangedByName = Trimmed(changedByName)
        });

        await _db.SaveChangesAsync();

        return ServiceResult.Ok(
            $"Order {order.ReferenceNumber} is now {OrderStatusRules.Label(status).ToLowerInvariant()}.");
    }

    private async Task<Customer> GetOrCreateCustomerAsync(
        string comparison, string display, OrderFormViewModel form)
    {
        var customer = await _db.Customers
            .FirstOrDefaultAsync(entry => entry.PhoneNormalized == comparison);

        if (customer is null)
        {
            customer = new Customer
            {
                FullName = form.FullName.Trim(),
                PhoneNumber = display,
                PhoneNormalized = comparison,
                Email = Trimmed(form.Email),
                City = form.City.Trim(),
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            _db.Customers.Add(customer);
        }
        else if (string.IsNullOrWhiteSpace(customer.Email) && Trimmed(form.Email) is { } email)
        {
            // A returning customer who has never given an email gets one now, so
            // later confirmations can reach them.
            customer.Email = email;
        }

        return customer;
    }

    /// <summary>A short, readable reference such as OR-20261204-7K4QP.</summary>
    private async Task<string> GenerateReferenceAsync()
    {
        var date = DateOnly.FromDateTime(DateTime.Now);

        for (var attempt = 0; attempt < 8; attempt++)
        {
            var suffix = Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
            var reference = $"OR-{date:yyyyMMdd}-{suffix}";

            if (!await _db.Orders.AnyAsync(order => order.ReferenceNumber == reference))
            {
                return reference;
            }
        }

        return $"OR-{date:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..10].ToUpperInvariant()}";
    }

    /// <summary>
    /// The address and area checks shared by the single-product and cart
    /// checkout paths, so both accept and refuse the same addresses.
    /// </summary>
    private void AddDeliveryErrors(List<string> errors, OrderFormViewModel form)
    {
        if (form.Fulfilment != FulfilmentMethod.Delivery)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(form.Address))
        {
            errors.Add("Enter the delivery address, or choose showroom pickup.");
        }

        if (_settings.DeliversTo(form.City))
        {
            return;
        }

        var area = string.Join(", ", _settings.DeliveryCityList());

        errors.Add(string.IsNullOrWhiteSpace(form.City)
            ? $"Delivery is only available in {area}. Choose showroom pickup, or call us and we will arrange something else."
            : $"Delivery is only available in {area}, so we cannot deliver to {form.City.Trim()}. " +
              "Choose showroom pickup, or call us and we will arrange something else.");
    }

    private static string? Trimmed(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}