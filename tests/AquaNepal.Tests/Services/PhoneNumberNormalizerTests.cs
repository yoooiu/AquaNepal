using AquaNepal.Web.Services;

namespace AquaNepal.Tests.Services;

public class PhoneNumberNormalizerTests
{
    [Theory]
    [InlineData("9800000001")]
    [InlineData("980000000 1")]
    [InlineData("98000-000-01")]
    [InlineData("+977 98-0000-0001")]
    [InlineData("9779800000001")]
    [InlineData("009779800000001")]
    [InlineData("+977 (0) 9800000001")]
    [InlineData("  +977 980 000 0001  ")]
    public void Every_common_format_produces_the_same_key(string input)
    {
        var ok = PhoneNumberNormalizer.TryNormalize(input, out var phone, out var error);

        Assert.True(ok, error);
        Assert.Equal("9779800000001", phone.Comparison);
        Assert.Equal("9800000001", phone.Display);
    }

    [Theory]
    [InlineData("01-4123456")]
    [InlineData("014123456")]
    [InlineData("+977 1-4123456")]
    [InlineData("00977 14123456")]
    public void Landline_numbers_normalise_to_one_key_and_keep_the_trunk_zero(string input)
    {
        var ok = PhoneNumberNormalizer.TryNormalize(input, out var phone, out var error);

        Assert.True(ok, error);
        Assert.Equal("97714123456", phone.Comparison);
        Assert.Equal("014123456", phone.Display);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a number")]
    [InlineData("123")]
    [InlineData("9800000001123456789")]
    [InlineData("981015120")]
    [InlineData("+977 98")]
    [InlineData("+")]
    public void Values_without_a_usable_nepali_number_are_rejected(string? input)
    {
        var ok = PhoneNumberNormalizer.TryNormalize(input, out _, out var error);

        Assert.False(ok);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void A_mobile_must_have_all_ten_digits()
    {
        PhoneNumberNormalizer.TryNormalize("980000000", out _, out var error);

        Assert.Equal("Enter a valid Nepali phone number, for example 9800000001.", error);
    }

    [Fact]
    public void A_missing_number_asks_for_one()
    {
        PhoneNumberNormalizer.TryNormalize(null, out _, out var error);

        Assert.Equal("Enter a phone number.", error);
    }
}
