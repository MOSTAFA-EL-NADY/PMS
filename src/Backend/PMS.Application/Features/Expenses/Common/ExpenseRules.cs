using System.Text.RegularExpressions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Time;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.Common;

/// <summary>Frequency codes the UI sends and translates (`expenses.frequency.*`).</summary>
public static class ExpenseFrequencyCodes
{
    public static bool TryParse(string? code, out ExpenseFrequency frequency)
    {
        frequency = default;
        return !string.IsNullOrWhiteSpace(code)
            && !int.TryParse(code, out _)
            && Enum.TryParse(code.Trim(), ignoreCase: true, out frequency)
            && Enum.IsDefined(frequency);
    }

    public static string ToCode(ExpenseFrequency frequency) => frequency.ToString().ToLowerInvariant();
}

public static partial class ExpenseRules
{
    /// <summary>
    /// "Today" for an expense's due dates: the date in its branch's time zone, or in the tenant's
    /// main zone when it has no branch.
    /// </summary>
    public static DateOnly Today(string? storeZone, string tenantZone) => TimeZones.Today(storeZone ?? tenantZone);

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    /// <summary>Trimmed, inner whitespace collapsed — so "Rent " and "Rent" are one category.</summary>
    public static string NormalizeCategory(string category) => Spaces().Replace(category.Trim(), " ");

    public static string? NormalizeNote(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();

    /// <summary>Rules shared by one-off and recurring expenses.</summary>
    public static void ValidateCommon<T>(this AbstractValidator<T> v, Func<T, decimal> amount, Func<T, string> category, Func<T, string?> note)
    {
        v.RuleFor(x => amount(x)).GreaterThan(0).LessThanOrEqualTo(DecimalPrecision.MaxMoney).OverridePropertyName("Amount");
        v.RuleFor(x => category(x)).NotEmpty().MaximumLength(FieldLengths.ExpenseCategory).OverridePropertyName("Category");
        v.RuleFor(x => note(x)).MaximumLength(FieldLengths.ExpenseNote).OverridePropertyName("Note");
    }

    public static void ValidateRecurring<T>(this AbstractValidator<T> v, Func<T, SaveRecurringExpenseRequest> request)
    {
        v.ValidateCommon(x => request(x).Amount, x => request(x).Category, x => request(x).Note);
        v.RuleFor(x => request(x).StartDate).NotEmpty().OverridePropertyName("StartDate");
        v.RuleFor(x => request(x).Frequency)
            .Must(code => ExpenseFrequencyCodes.TryParse(code, out _))
            .WithMessage(x => $"Unknown frequency '{request(x).Frequency}'.")
            .WithErrorCode(ErrorCodes.Expense.InvalidFrequency)
            .WithState(x => new Dictionary<string, object?> { ["frequency"] = request(x).Frequency })
            .OverridePropertyName("Frequency");
        v.RuleFor(x => request(x).EndDate)
            .Must((x, end) => end is null || end >= request(x).StartDate)
            .WithMessage("A recurring expense cannot end before it starts.")
            .WithErrorCode(ErrorCodes.Expense.EndBeforeStart)
            .OverridePropertyName("EndDate");
    }

    /// <summary>A store filter / assignment must be one of the tenant's stores (inactive ones included).</summary>
    public static async Task EnsureStoreAsync(this IGenericRepository<Store> stores, Guid? storeId, CancellationToken ct)
    {
        if (storeId is { } id && id != Guid.Empty && !await stores.Query().AnyAsync(s => s.Id == id, ct))
            throw new NotFoundException(ErrorCodes.Store.NotFound, "Store not found.");
    }

    public static Guid? StoreOrNull(Guid? storeId) => storeId is { } id && id != Guid.Empty ? id : null;

    public static IQueryable<ExpenseDto> ToDtos(this IQueryable<Expense> expenses) => expenses.Select(e => new ExpenseDto
    {
        Id = e.Id,
        Date = e.Date,
        Amount = e.Amount,
        Category = e.Category,
        StoreId = e.StoreId,
        Store = e.Store != null ? e.Store.Name : null,
        Note = e.Note,
        RecurringExpenseId = e.RecurringExpenseId
    });

    public static RecurringExpenseDto ToDto(this RecurringExpense r, string? store, DateOnly today) => new()
    {
        Id = r.Id,
        Category = r.Category,
        Amount = r.Amount,
        StoreId = r.StoreId,
        Store = store,
        Note = r.Note,
        Frequency = ExpenseFrequencyCodes.ToCode(r.Frequency),
        StartDate = r.StartDate,
        EndDate = r.EndDate,
        IsActive = r.IsActive,
        NextDueDate = r.NextDueDate(today)
    };

    public static void Apply(this RecurringExpense r, SaveRecurringExpenseRequest request)
    {
        ExpenseFrequencyCodes.TryParse(request.Frequency, out var frequency); // validated already
        r.Category = NormalizeCategory(request.Category);
        r.Amount = MoneyMath.Round(request.Amount);
        r.StoreId = StoreOrNull(request.StoreId);
        r.Note = NormalizeNote(request.Note);
        r.Frequency = frequency;
        r.StartDate = request.StartDate;
        r.EndDate = request.EndDate;
    }

    public static void Apply(this Expense e, SaveExpenseRequest request)
    {
        e.Date = request.Date;
        e.Amount = MoneyMath.Round(request.Amount);
        e.Category = NormalizeCategory(request.Category);
        e.StoreId = StoreOrNull(request.StoreId);
        e.Note = NormalizeNote(request.Note);
    }

    public static async Task<RecurringExpenseDto> LoadDtoAsync(this IGenericRepository<RecurringExpense> recurring, Guid id, IBusinessTimeZones zones, CancellationToken ct)
    {
        var row = await recurring.Query().Where(r => r.Id == id)
            .Select(r => new { Entity = r, Store = r.Store != null ? r.Store.Name : null, Zone = r.Store != null ? r.Store.TimeZone : null })
            .FirstAsync(ct);
        return row.Entity.ToDto(row.Store, Today(row.Zone, await zones.TenantAsync(ct)));
    }
}
