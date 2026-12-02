using System.ComponentModel.DataAnnotations;
using AquaNepal.Web.Models.ViewModels.Account;
using AquaNepal.Web.Models.ViewModels.Customers;
using AquaNepal.Web.Models.ViewModels.Staff;

namespace AquaNepal.Tests.Validation;

public class ViewModelValidationTests
{
    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void Login_requires_email_and_password()
    {
        var errors = Validate(new LoginViewModel());

        Assert.Equal(2, errors.Count);
        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(LoginViewModel.Email)));
        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(LoginViewModel.Password)));
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("no-at-sign.com")]
    [InlineData("@aquanepal.com")]
    public void Login_rejects_malformed_email(string email)
    {
        var errors = Validate(new LoginViewModel { Email = email, Password = "Password1" });

        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(LoginViewModel.Email)));
    }

    [Fact]
    public void Login_accepts_valid_credentials()
    {
        var errors = Validate(new LoginViewModel
        {
            Email = "admin@aquanepal.com",
            Password = "Admin@12345"
        });

        Assert.Empty(errors);
    }

    [Fact]
    public void Create_staff_rejects_mismatched_passwords()
    {
        var errors = Validate(new CreateStaffViewModel
        {
            FullName = "Sita Sharma",
            Email = "sita@aquanepal.com",
            Role = "Staff",
            Password = "Password1",
            ConfirmPassword = "Password2"
        });

        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(CreateStaffViewModel.ConfirmPassword)));
    }

    [Fact]
    public void Create_staff_rejects_short_passwords()
    {
        var errors = Validate(new CreateStaffViewModel
        {
            FullName = "Sita Sharma",
            Email = "sita@aquanepal.com",
            Role = "Staff",
            Password = "short",
            ConfirmPassword = "short"
        });

        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(CreateStaffViewModel.Password)));
    }

    [Fact]
    public void Create_staff_accepts_a_complete_form()
    {
        var errors = Validate(new CreateStaffViewModel
        {
            FullName = "Sita Sharma",
            Email = "sita@aquanepal.com",
            PhoneNumber = "9812345678",
            Role = "Technician",
            Password = "Password1",
            ConfirmPassword = "Password1",
            IsActive = true
        });

        Assert.Empty(errors);
    }

    [Fact]
    public void Create_customer_requires_a_name_and_phone_number()
    {
        var errors = Validate(new CustomerFormViewModel { FullName = "", PhoneNumber = "" });

        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(CustomerFormViewModel.FullName)));
        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(CustomerFormViewModel.PhoneNumber)));
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("ramesh@")]
    public void Create_customer_rejects_a_malformed_email(string email)
    {
        var errors = Validate(new CustomerFormViewModel
        {
            FullName = "Ramesh Shrestha",
            PhoneNumber = "9800000001",
            City = "Kathmandu",
            Email = email
        });

        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(CustomerFormViewModel.Email)));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("98-abc-000")]
    public void Create_customer_rejects_a_malformed_phone_number(string phone)
    {
        var errors = Validate(new CustomerFormViewModel
        {
            FullName = "Ramesh Shrestha",
            PhoneNumber = phone,
            City = "Kathmandu"
        });

        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(CustomerFormViewModel.PhoneNumber)));
    }

    [Fact]
    public void Create_customer_accepts_a_complete_form()
    {
        var errors = Validate(new CustomerFormViewModel
        {
            FullName = "Ramesh Shrestha",
            PhoneNumber = "9800000001",
            Email = "ramesh@example.com",
            Address = "Baneshwor",
            City = "Kathmandu",
            Notes = "Corner tank.",
            IsActive = true
        });

        Assert.Empty(errors);
    }

    [Fact]
    public void Create_customer_allows_the_optional_fields_to_be_empty()
    {
        var errors = Validate(new CustomerFormViewModel
        {
            FullName = "Ramesh Shrestha",
            PhoneNumber = "9800000001",
            City = "Kathmandu"
        });

        Assert.Empty(errors);
    }

    [Fact]
    public void Edit_staff_requires_an_id()
    {
        var errors = Validate(new EditStaffViewModel
        {
            Id = string.Empty,
            FullName = "Sita Sharma",
            Email = "sita@aquanepal.com",
            Role = "Staff"
        });

        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(EditStaffViewModel.Id)));
    }
}
