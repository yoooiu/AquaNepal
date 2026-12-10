using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Appointments;
using AquaNepal.Web.Models.ViewModels.Services;
using AquaNepal.Web.Security;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Web.Services;

public class AppointmentService : IAppointmentService
{
    public const int DefaultPageSize = 10;
    private const int MaxPageSize = 100;

    private readonly ApplicationDbContext _db;

    public AppointmentService(ApplicationDbContext db)
    {
        _db = db;
    }

    // -----------------------------------------------------------------------
    // Reading
    // -----------------------------------------------------------------------

    public async Task<AppointmentListViewModel> SearchAsync(AppointmentFilter filter)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, MaxPageSize);
        var today = Today();
        var scope = (filter.Scope ?? "upcoming").Trim().ToLowerInvariant();

        var appointments = _db.Appointments.AsNoTracking();

        appointments = scope switch
        {
            "today" => appointments.Where(appointment => appointment.AppointmentDate == today),
            "past" => appointments.Where(appointment =>
                appointment.AppointmentDate != null && appointment.AppointmentDate < today),
            "all" => appointments,
            // Requests that arrived through the website have no date until staff
            // schedule them, so they belong with the upcoming work.
            _ => appointments.Where(appointment =>
                appointment.AppointmentDate == null || appointment.AppointmentDate >= today)
        };

        if (filter.Status is not null)
        {
            appointments = appointments.Where(appointment => appointment.Status == filter.Status);
        }

        if (filter.Date is not null)
        {
            appointments = appointments.Where(appointment => appointment.AppointmentDate == filter.Date);
        }

        var term = filter.Query?.Trim();

        if (!string.IsNullOrWhiteSpace(term))
        {
            // A phone number should match however it was typed.
            var phoneKey = PhoneNumberNormalizer.TryNormalize(term, out var normalizedPhone, out _)
                ? normalizedPhone.Comparison
                : null;

            appointments = appointments.Where(appointment =>
                appointment.ReferenceNumber.Contains(term) ||
                appointment.Customer!.FullName.Contains(term) ||
                appointment.Customer.PhoneNumber.Contains(term) ||
                (phoneKey != null && appointment.Customer.PhoneNormalized.Contains(phoneKey)));
        }

        var totalCount = await appointments.CountAsync();

        var rows = await appointments
            .Select(appointment => new AppointmentListItemViewModel
            {
                Id = appointment.Id,
                ReferenceNumber = appointment.ReferenceNumber,
                CustomerName = appointment.Customer!.FullName,
                CustomerPhone = appointment.Customer.PhoneNumber,
                ServiceName = appointment.Service!.Name,
                TechnicianName = appointment.Technician != null
                    ? appointment.Technician.FullName
                    : null,
                AppointmentDate = appointment.AppointmentDate,
                StartTime = appointment.StartTime,
                EndTime = appointment.EndTime,
                Status = appointment.Status,
                EstimatedCost = appointment.EstimatedCost
            })
            .ToListAsync();

        // Upcoming work reads best soonest first; history reads best newest first.
        // The sort runs in memory because SQLite cannot ORDER BY a TimeSpan, and the
        // appointment book of a small business is small enough to sort per request.
        // Unscheduled requests come first in the upcoming list because they still
        // need a slot. In history they come last, where they no longer distract.
        var ordered = scope is "past" or "all"
            ? rows.OrderBy(row => row.AppointmentDate is null)
                .ThenByDescending(row => row.AppointmentDate)
                .ThenByDescending(row => row.StartTime)
            : rows.OrderBy(row => row.AppointmentDate is not null)
                .ThenBy(row => row.AppointmentDate)
                .ThenBy(row => row.StartTime);

        var items = ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new AppointmentListViewModel
        {
            Appointments = items,
            Filter = new AppointmentFilter
            {
                Query = term,
                Status = filter.Status,
                Date = filter.Date,
                Scope = scope,
                Page = page,
                PageSize = pageSize
            },
            TotalCount = totalCount
        };
    }

    public async Task<AppointmentDetailsViewModel?> GetDetailsAsync(int id)
    {
        if (id <= 0)
        {
            return null;
        }

        return await _db.Appointments
            .AsNoTracking()
            .Where(appointment => appointment.Id == id)
            .Select(appointment => new AppointmentDetailsViewModel
            {
                Id = appointment.Id,
                ReferenceNumber = appointment.ReferenceNumber,
                CustomerId = appointment.CustomerId,
                CustomerName = appointment.Customer!.FullName,
                CustomerPhone = appointment.Customer.PhoneNumber,
                CustomerEmail = appointment.Customer.Email,
                CustomerCity = appointment.Customer.City,
                ServiceId = appointment.ServiceId,
                ServiceName = appointment.Service!.Name,
                ServiceDescription = appointment.Service.Description,
                DurationMinutes = appointment.Service.DurationMinutes,
                ServiceBasePrice = appointment.Service.BasePrice,
                MaintenancePlanId = appointment.MaintenancePlanId,
                MaintenancePlanTitle = appointment.MaintenancePlan != null
                    ? appointment.MaintenancePlan.Title
                    : null,
                TechnicianId = appointment.TechnicianId,
                TechnicianName = appointment.Technician != null
                    ? appointment.Technician.FullName
                    : null,
                AppointmentDate = appointment.AppointmentDate,
                StartTime = appointment.StartTime,
                EndTime = appointment.EndTime,
                Status = appointment.Status,
                AquariumType = appointment.AquariumType,
                Requirements = appointment.Requirements,
                AdminNotes = appointment.AdminNotes,
                EstimatedCost = appointment.EstimatedCost,
                CreatedAt = appointment.CreatedAt,
                UpdatedAt = appointment.UpdatedAt
            })
            .FirstOrDefaultAsync();
    }

    public async Task<AppointmentFormViewModel> NewFormAsync()
    {
        var form = new AppointmentFormViewModel();
        await FillOptionsAsync(form);
        return form;
    }

    public async Task<AppointmentFormViewModel?> GetForEditAsync(int id)
    {
        var form = await _db.Appointments
            .AsNoTracking()
            .Where(appointment => appointment.Id == id)
            .Select(appointment => new AppointmentFormViewModel
            {
                Id = appointment.Id,
                CustomerId = appointment.CustomerId,
                ServiceId = appointment.ServiceId,
                TechnicianId = appointment.TechnicianId,
                AppointmentDate = appointment.AppointmentDate,
                StartTime = appointment.StartTime,
                AquariumType = appointment.AquariumType,
                Requirements = appointment.Requirements,
                AdminNotes = appointment.AdminNotes,
                EstimatedCost = appointment.EstimatedCost,
                Status = appointment.Status
            })
            .FirstOrDefaultAsync();

        if (form is null)
        {
            return null;
        }

        await FillOptionsAsync(form);
        return form;
    }

    // -----------------------------------------------------------------------
    // Back-office booking
    // -----------------------------------------------------------------------

    public async Task<ServiceResult> CreateAsync(AppointmentFormViewModel model)
    {
        var validation = await ValidateAsync(model, allowInactiveService: false, allowPastDate: false);

        if (validation is not null)
        {
            return validation;
        }

        var service = await _db.Services.FirstAsync(entry => entry.Id == model.ServiceId);
        var start = model.StartTime!.Value;
        var end = start.Add(TimeSpan.FromMinutes(service.DurationMinutes));

        if (!await IsTechnicianFreeAsync(model.TechnicianId, model.AppointmentDate!.Value, start, end, null))
        {
            return ServiceResult.Fail(ConflictMessage(model.AppointmentDate.Value, start, end));
        }

        var appointment = new Appointment
        {
            ReferenceNumber = await GenerateReferenceAsync(model.AppointmentDate.Value),
            CustomerId = model.CustomerId!.Value,
            ServiceId = service.Id,
            TechnicianId = string.IsNullOrWhiteSpace(model.TechnicianId) ? null : model.TechnicianId,
            AppointmentDate = model.AppointmentDate.Value,
            StartTime = start,
            EndTime = end,
            Status = AppointmentStatus.Pending,
            AquariumType = Trimmed(model.AquariumType),
            Requirements = Trimmed(model.Requirements),
            AdminNotes = Trimmed(model.AdminNotes),
            EstimatedCost = model.EstimatedCost > 0 ? model.EstimatedCost : service.BasePrice,
            CreatedAt = DateTime.UtcNow
        };

        _db.Appointments.Add(appointment);
        await _db.SaveChangesAsync();

        return ServiceResult.Ok(
            $"Appointment {appointment.ReferenceNumber} was booked for {appointment.AppointmentDate:ddd d MMM} at {appointment.StartTime:hh\\:mm}.");
    }

    public async Task<ServiceResult> UpdateAsync(AppointmentFormViewModel model)
    {
        if (model.Id is null or <= 0)
        {
            return ServiceResult.Fail("That appointment could not be found.");
        }

        var appointment = await _db.Appointments.FirstOrDefaultAsync(entry => entry.Id == model.Id);

        if (appointment is null)
        {
            return ServiceResult.Fail("That appointment no longer exists.");
        }

        if (appointment.Status == AppointmentStatus.Completed)
        {
            return ServiceResult.Fail("A completed appointment can no longer be changed.");
        }

        var validation = await ValidateAsync(model, allowInactiveService: true, allowPastDate: true);

        if (validation is not null)
        {
            return validation;
        }

        var service = await _db.Services.FirstAsync(entry => entry.Id == model.ServiceId);
        var start = model.StartTime!.Value;
        var end = start.Add(TimeSpan.FromMinutes(service.DurationMinutes));

        if (!await IsTechnicianFreeAsync(model.TechnicianId, model.AppointmentDate!.Value, start, end, appointment.Id))
        {
            return ServiceResult.Fail(ConflictMessage(model.AppointmentDate.Value, start, end));
        }

        appointment.CustomerId = model.CustomerId!.Value;
        appointment.ServiceId = service.Id;
        appointment.TechnicianId = string.IsNullOrWhiteSpace(model.TechnicianId) ? null : model.TechnicianId;
        appointment.AppointmentDate = model.AppointmentDate!.Value;
        appointment.StartTime = start;
        appointment.EndTime = end;
        appointment.AquariumType = Trimmed(model.AquariumType);
        appointment.Requirements = Trimmed(model.Requirements);
        appointment.AdminNotes = Trimmed(model.AdminNotes);
        appointment.EstimatedCost = model.EstimatedCost > 0 ? model.EstimatedCost : service.BasePrice;
        appointment.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return ServiceResult.Ok($"Appointment {appointment.ReferenceNumber} was updated.");
    }

    public async Task<ServiceResult> ChangeStatusAsync(int id, AppointmentStatus status)
    {
        var appointment = await _db.Appointments.FirstOrDefaultAsync(entry => entry.Id == id);

        if (appointment is null)
        {
            return ServiceResult.Fail("That appointment no longer exists.");
        }

        if (appointment.Status == status)
        {
            return ServiceResult.Ok(
                $"Appointment {appointment.ReferenceNumber} is already {AppointmentStatusRules.Label(status).ToLowerInvariant()}.");
        }

        if (!AppointmentStatusRules.CanTransition(appointment.Status, status))
        {
            return ServiceResult.Fail(
                $"A {AppointmentStatusRules.Label(appointment.Status).ToLowerInvariant()} appointment cannot be marked as " +
                $"{AppointmentStatusRules.Label(status).ToLowerInvariant()}.");
        }

        if (status == AppointmentStatus.Confirmed && string.IsNullOrWhiteSpace(appointment.TechnicianId))
        {
            return ServiceResult.Fail("Assign a technician before confirming this appointment.");
        }

        appointment.Status = status;
        appointment.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return ServiceResult.Ok(
            $"Appointment {appointment.ReferenceNumber} is now {AppointmentStatusRules.Label(status).ToLowerInvariant()}.");
    }

    // -----------------------------------------------------------------------
    // Public booking
    // -----------------------------------------------------------------------

    public async Task<PublicBookingFormViewModel> NewPublicFormAsync(string? serviceSlug = null, int? planId = null)
    {
        var catalogue = await _db.Services
            .AsNoTracking()
            .Where(service => service.IsActive)
            .OrderBy(service => service.Name)
            .Select(service => new
            {
                service.Id,
                service.Name,
                service.Slug,
                service.DurationMinutes,
                service.BasePrice,
                service.BookingPrompt
            })
            .ToListAsync();

        var form = new PublicBookingFormViewModel
        {
            Services = catalogue
                .Select(service => new ServiceOptionViewModel(
                    service.Id, service.Name, service.DurationMinutes, service.BasePrice, service.BookingPrompt))
                .ToList()
        };

        // The slug comes from a public link, so an unknown, renamed or paused one
        // simply leaves the dropdown on its placeholder instead of failing the page.
        var plan = planId is null
            ? null
            : await _db.MaintenancePlans
                .AsNoTracking()
                .FirstOrDefaultAsync(entry => entry.Id == planId);

        if (plan is not null)
        {
            form.MaintenancePlanId = plan.Id;
            form.MaintenancePlanTitle = plan.Title;
            serviceSlug ??= "aquarium-maintenance";
        }

        var slug = serviceSlug?.Trim();

        if (!string.IsNullOrEmpty(slug))
        {
            form.ServiceId = catalogue
                .FirstOrDefault(service => string.Equals(
                    service.Slug, slug, StringComparison.OrdinalIgnoreCase))
                ?.Id;
        }

        return form;
    }

    public async Task<IReadOnlyList<string>> GetActiveServiceSlugsAsync() =>
        await _db.Services
            .AsNoTracking()
            .Where(service => service.IsActive)
            .Select(service => service.Slug)
            .ToListAsync();

    public async Task<BookingResult> CreatePublicBookingAsync(PublicBookingFormViewModel model)
    {
        var errors = new List<string>();

        if (!PhoneNumberNormalizer.TryNormalize(model.PhoneNumber, out var phone, out var phoneError))
        {
            errors.Add(phoneError);
        }

        var service = model.ServiceId is null
            ? null
            : await _db.Services.FirstOrDefaultAsync(entry => entry.Id == model.ServiceId && entry.IsActive);

        if (service is null)
        {
            errors.Add("Choose one of the services we currently offer.");
        }

        var plan = model.MaintenancePlanId is null
            ? null
            : await _db.MaintenancePlans.FirstOrDefaultAsync(entry => entry.Id == model.MaintenancePlanId);

        if (errors.Count > 0)
        {
            return BookingResult.Fail(errors);
        }

        // The visitor has no account, so an existing customer is matched by the
        // normalised phone number. A new number becomes a new customer record.
        var customer = await _db.Customers
            .FirstOrDefaultAsync(entry => entry.PhoneNormalized == phone.Comparison);

        if (customer is null)
        {
            customer = new Customer
            {
                FullName = model.FullName.Trim(),
                PhoneNumber = phone.Display,
                PhoneNormalized = phone.Comparison,
                Email = Trimmed(model.Email),
                City = model.City.Trim(),
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            _db.Customers.Add(customer);
        }

        var selectedService = service!;

        // The visitor does not pick a slot any more: the request is stored without
        // a date or time and staff arrange both when they call back to confirm.
        var appointment = new Appointment
        {
            ReferenceNumber = await GenerateReferenceAsync(Today()),
            Customer = customer,
            ServiceId = selectedService.Id,
            MaintenancePlanId = plan?.Id,
            Status = AppointmentStatus.Pending,
            AquariumType = Trimmed(model.AquariumType),
            Requirements = Trimmed(model.Requirements),
            EstimatedCost = selectedService.BasePrice,
            CreatedAt = DateTime.UtcNow
        };

        _db.Appointments.Add(appointment);
        await _db.SaveChangesAsync();

        return BookingResult.Ok(new BookingConfirmationViewModel
        {
            ReferenceNumber = appointment.ReferenceNumber,
            CustomerName = customer.FullName,
            ServiceName = selectedService.Name,
            MaintenancePlanTitle = plan?.Title,
            EstimatedCost = appointment.EstimatedCost
        });
    }

    public async Task<BookingConfirmationViewModel?> GetConfirmationAsync(string referenceNumber) =>
        await _db.Appointments
            .AsNoTracking()
            .Where(appointment => appointment.ReferenceNumber == referenceNumber)
            .Select(appointment => new BookingConfirmationViewModel
            {
                ReferenceNumber = appointment.ReferenceNumber,
                CustomerName = appointment.Customer!.FullName,
                ServiceName = appointment.Service!.Name,
                MaintenancePlanTitle = appointment.MaintenancePlan != null
                    ? appointment.MaintenancePlan.Title
                    : null,
                EstimatedCost = appointment.EstimatedCost
            })
            .FirstOrDefaultAsync();

    public async Task<PublicBookingViewModel?> GetPublicBookingAsync(
        string referenceNumber,
        string phoneNumber)
    {
        if (!PhoneNumberNormalizer.TryNormalize(phoneNumber, out var phone, out _))
        {
            return null;
        }

        var reference = referenceNumber?.Trim() ?? string.Empty;

        return await _db.Appointments
            .AsNoTracking()
            .Where(appointment => appointment.ReferenceNumber == reference &&
                                  appointment.Customer!.PhoneNormalized == phone.Comparison)
            .Select(appointment => new PublicBookingViewModel
            {
                ReferenceNumber = appointment.ReferenceNumber,
                CustomerName = appointment.Customer!.FullName,
                PhoneNumber = appointment.Customer.PhoneNumber,
                ServiceName = appointment.Service!.Name,
                MaintenancePlanTitle = appointment.MaintenancePlan != null
                    ? appointment.MaintenancePlan.Title
                    : null,
                Status = appointment.Status,
                AppointmentDate = appointment.AppointmentDate,
                StartTime = appointment.StartTime,
                EndTime = appointment.EndTime,
                EstimatedCost = appointment.EstimatedCost
            })
            .FirstOrDefaultAsync();
    }

    public async Task<ServiceResult> CancelPublicBookingAsync(
        string referenceNumber,
        string phoneNumber)
    {
        if (!PhoneNumberNormalizer.TryNormalize(phoneNumber, out var phone, out _))
        {
            return ServiceResult.Fail("That reference and phone number do not match a booking.");
        }

        var reference = referenceNumber?.Trim() ?? string.Empty;

        var appointment = await _db.Appointments
            .Include(entry => entry.Customer)
            .FirstOrDefaultAsync(entry => entry.ReferenceNumber == reference &&
                                          entry.Customer!.PhoneNormalized == phone.Comparison);

        if (appointment is null)
        {
            return ServiceResult.Fail("That reference and phone number do not match a booking.");
        }

        if (!AppointmentStatusRules.CanTransition(appointment.Status, AppointmentStatus.Cancelled))
        {
            return ServiceResult.Fail(
                $"This booking is {AppointmentStatusRules.Label(appointment.Status).ToLowerInvariant()} " +
                "and can no longer be cancelled here. Please call us and we will sort it out.");
        }

        appointment.Status = AppointmentStatus.Cancelled;
        appointment.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return ServiceResult.Ok(
            $"Booking {appointment.ReferenceNumber} is cancelled. Thank you for letting us know.");
    }

    // -----------------------------------------------------------------------
    // Shared rules
    // -----------------------------------------------------------------------

    /// <summary>
    /// The checks both create and update need. Returns null when the form is
    /// valid, or the failed result the controller should show.
    /// </summary>
    private async Task<ServiceResult?> ValidateAsync(
        AppointmentFormViewModel model,
        bool allowInactiveService,
        bool allowPastDate)
    {
        if (model.CustomerId is null)
        {
            return ServiceResult.Fail("Choose a customer.");
        }

        if (!await _db.Customers.AnyAsync(customer => customer.Id == model.CustomerId))
        {
            return ServiceResult.Fail("That customer could not be found.");
        }

        if (model.ServiceId is null)
        {
            return ServiceResult.Fail("Choose a service.");
        }

        var service = await _db.Services
            .AsNoTracking()
            .FirstOrDefaultAsync(entry => entry.Id == model.ServiceId);

        if (service is null)
        {
            return ServiceResult.Fail("That service could not be found.");
        }

        if (!service.IsActive && !allowInactiveService)
        {
            return ServiceResult.Fail($"{service.Name} is paused and cannot take new bookings.");
        }

        if (model.AppointmentDate is null)
        {
            return ServiceResult.Fail("Choose the appointment date.");
        }

        if (!allowPastDate && model.AppointmentDate.Value < Today())
        {
            return ServiceResult.Fail("Choose a date from today onwards.");
        }

        if (model.StartTime is null)
        {
            return ServiceResult.Fail("Choose a start time.");
        }

        if (!await IsTechnicianAsync(model.TechnicianId))
        {
            return ServiceResult.Fail("Choose a technician from the staff list, or leave it unassigned.");
        }

        return null;
    }

    /// <summary>
    /// True when the technician has no other live appointment overlapping the
    /// requested window. Touching slots (one ends exactly when the next starts)
    /// are allowed.
    /// </summary>
    private async Task<bool> IsTechnicianFreeAsync(
        string? technicianId,
        DateOnly date,
        TimeSpan start,
        TimeSpan end,
        int? excludeAppointmentId)
    {
        if (string.IsNullOrWhiteSpace(technicianId))
        {
            return true;
        }

        // Only this technician's day is loaded. Comparing the times in memory keeps
        // the check identical on SQL Server and SQLite (which stores a TimeSpan as
        // text and cannot compare it in SQL), and the day is small either way.
        var sameDay = await _db.Appointments
            .AsNoTracking()
            .Where(appointment =>
                appointment.TechnicianId == technicianId &&
                appointment.AppointmentDate == date)
            .Select(appointment => new
            {
                appointment.Id,
                appointment.StartTime,
                appointment.EndTime,
                appointment.Status
            })
            .ToListAsync();

        var clash = sameDay.Any(appointment =>
            (excludeAppointmentId == null || appointment.Id != excludeAppointmentId) &&
            (appointment.Status == AppointmentStatus.Pending ||
             appointment.Status == AppointmentStatus.Confirmed ||
             appointment.Status == AppointmentStatus.InProgress) &&
            appointment.StartTime < end &&
            start < appointment.EndTime);

        return !clash;
    }

    private static string ConflictMessage(DateOnly date, TimeSpan start, TimeSpan end) =>
        $"That technician already has an appointment on {date:ddd d MMM} that overlaps " +
        $"{start:hh\\:mm}–{end:hh\\:mm}. Choose another time or another technician.";

    private async Task<bool> IsTechnicianAsync(string? technicianId)
    {
        if (string.IsNullOrWhiteSpace(technicianId))
        {
            return true;
        }

        var roles = new[] { AppRoles.Technician, AppRoles.Staff };

        var exists = await (
            from user in _db.Users.AsNoTracking()
            join userRole in _db.UserRoles.AsNoTracking() on user.Id equals userRole.UserId
            join role in _db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
            where user.Id == technicianId && user.IsActive && roles.Contains(role.Name!)
            select user.Id)
            .AnyAsync();

        return exists;
    }

    private async Task FillOptionsAsync(AppointmentFormViewModel form)
    {
        form.Customers = await _db.Customers
            .AsNoTracking()
            .Where(customer => customer.IsActive)
            .OrderBy(customer => customer.FullName)
            .Select(customer => new CustomerOptionViewModel(
                customer.Id, customer.FullName, customer.PhoneNumber, customer.City))
            .ToListAsync();

        form.Services = await _db.Services
            .AsNoTracking()
            .Where(service => service.IsActive)
            .OrderBy(service => service.Name)
            .Select(service => new ServiceOptionViewModel(
                service.Id, service.Name, service.DurationMinutes, service.BasePrice, service.BookingPrompt))
            .ToListAsync();

        var roles = new[] { AppRoles.Technician, AppRoles.Staff };

        var technicians = await (
            from user in _db.Users.AsNoTracking()
            join userRole in _db.UserRoles.AsNoTracking() on user.Id equals userRole.UserId
            join role in _db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
            where user.IsActive && roles.Contains(role.Name!)
            select new TechnicianOptionViewModel(user.Id, user.FullName, role.Name!))
            .ToListAsync();

        form.Technicians = technicians
            .DistinctBy(technician => technician.Id)
            .OrderBy(technician => technician.FullName)
            .ToList();
    }

    /// <summary>
    /// A short, readable reference such as AN-20261201-7K4QP. The unique index on
    /// ReferenceNumber is the final safety net if two requests collide.
    /// </summary>
    private async Task<string> GenerateReferenceAsync(DateOnly date)
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var suffix = Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
            var reference = $"AN-{date:yyyyMMdd}-{suffix}";

            if (!await _db.Appointments.AnyAsync(appointment => appointment.ReferenceNumber == reference))
            {
                return reference;
            }
        }

        return $"AN-{date:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..10].ToUpperInvariant()}";
    }

    private static DateOnly Today() => DateOnly.FromDateTime(DateTime.Now);

    private static string? Trimmed(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
