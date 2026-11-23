using CoinBucket.Modules.Audit.Application.Accounts;
using CoinBucket.Modules.Audit.Application.AuditTrail;
using FluentValidation.TestHelper;

namespace CoinBucket.Modules.Audit.UnitTests.Application;

public class CloseAccountValidatorTests
{
    private readonly CloseAccountValidator _validator = new();

    [Fact]
    public void Accepts_populated_command()
    {
        var result = _validator.TestValidate(new CloseAccountCommand(Guid.NewGuid(), "pw", "CLOSE MY ACCOUNT"));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Rejects_empty_password(string? password)
    {
        var result = _validator.TestValidate(new CloseAccountCommand(Guid.NewGuid(), password!, "CLOSE MY ACCOUNT"));
        result.ShouldHaveValidationErrorFor(c => c.Password);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Rejects_empty_confirmation(string? confirmation)
    {
        var result = _validator.TestValidate(new CloseAccountCommand(Guid.NewGuid(), "pw", confirmation!));
        result.ShouldHaveValidationErrorFor(c => c.Confirmation);
    }
}

public class SearchAuditEntriesValidatorTests
{
    private readonly SearchAuditEntriesValidator _validator = new();

    [Fact]
    public void Accepts_defaults()
    {
        var result = _validator.TestValidate(new SearchAuditEntriesQuery(new AuditEntryFilter()));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Rejects_page_below_one()
    {
        var result = _validator.TestValidate(new SearchAuditEntriesQuery(new AuditEntryFilter(), Page: 0));
        result.ShouldHaveValidationErrorFor(q => q.Page);
    }

    [Fact]
    public void Rejects_page_size_above_200()
    {
        var result = _validator.TestValidate(new SearchAuditEntriesQuery(new AuditEntryFilter(), PageSize: 201));
        result.ShouldHaveValidationErrorFor(q => q.PageSize);
    }

    [Fact]
    public void Rejects_from_after_to()
    {
        var result = _validator.TestValidate(
            new SearchAuditEntriesQuery(
                new AuditEntryFilter(
                    From: DateTimeOffset.Parse("2026-11-12T00:00:00Z"),
                    To: DateTimeOffset.Parse("2026-11-11T00:00:00Z")
                )
            )
        );
        result.ShouldHaveValidationErrorFor("Filter.From");
    }
}

public class ExportAuditEntriesValidatorTests
{
    private readonly ExportAuditEntriesValidator _validator = new();

    [Fact]
    public void Accepts_up_to_cap()
    {
        var result = _validator.TestValidate(new ExportAuditEntriesQuery(new AuditEntryFilter(), MaxRows: 50_000));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Rejects_above_cap()
    {
        var result = _validator.TestValidate(new ExportAuditEntriesQuery(new AuditEntryFilter(), MaxRows: 50_001));
        result.ShouldHaveValidationErrorFor(q => q.MaxRows);
    }
}
