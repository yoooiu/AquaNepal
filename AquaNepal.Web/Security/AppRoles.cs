namespace AquaNepal.Web.Security;

/// <summary>
/// The roles used for authorization. Keeping the names in one place stops
/// typos between the seeder, the controllers and the views.
/// </summary>
public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string Staff = "Staff";
    public const string Technician = "Technician";
    public const string Receptionist = "Receptionist";

    /// <summary>Every role created at startup, in display order.</summary>
    public static readonly string[] All =
    {
        Admin,
        Manager,
        Staff,
        Technician,
        Receptionist
    };

    /// <summary>Roles allowed to sign in to the back office.</summary>
    public static readonly string[] BackOffice = All;

    /// <summary>
    /// Roles that may manage customers. Kept as a constant so it can be used
    /// directly in an [Authorize(Roles = ...)] attribute.
    /// </summary>
    public const string CustomerManagement = "Admin,Manager,Staff,Receptionist";

    /// <summary>
    /// Roles that may manage the service catalogue. Pricing is a management
    /// decision, so staff and receptionists can book a service but not change it.
    /// </summary>
    public const string ServiceManagement = "Admin,Manager";

    /// <summary>Roles that may open and update appointments, including technicians.</summary>
    public const string AppointmentManagement = "Admin,Manager,Staff,Receptionist,Technician";

    /// <summary>
    /// Roles that may read customer feedback and choose what appears on the
    /// home page. Technicians never see customer contact details here.
    /// </summary>
    public const string FeedbackManagement = "Admin,Manager,Staff,Receptionist";

    /// <summary>
    /// Roles that may add and edit products and their stock. Pricing is a
    /// management decision, so technicians and general staff cannot change it.
    /// </summary>
    public const string ProductManagement = "Admin,Manager,Receptionist";

    /// <summary>Roles that may process customer orders.</summary>
    public const string OrderManagement = "Admin,Manager,Staff,Receptionist";
}
