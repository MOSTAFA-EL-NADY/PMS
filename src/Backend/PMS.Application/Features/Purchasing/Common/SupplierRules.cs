using FluentValidation;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.Common;

/// <summary>Rules shared by creating and editing a supplier.</summary>
internal static class SupplierRules
{
    public static void Validate<T>(this AbstractValidator<T> v, Func<T, SaveSupplierRequest> request)
    {
        v.RuleFor(x => request(x).Name).NotEmpty().MaximumLength(FieldLengths.SupplierName);
        v.RuleFor(x => request(x).ContactName).MaximumLength(FieldLengths.ContactName);
        v.RuleFor(x => request(x).Email).MaximumLength(FieldLengths.Email).EmailAddress()
            .When(x => !string.IsNullOrWhiteSpace(request(x).Email));
        v.RuleFor(x => request(x).Phone).MaximumLength(FieldLengths.Phone);
        v.RuleFor(x => request(x).Address).MaximumLength(FieldLengths.Address);
        v.RuleFor(x => request(x).Notes).MaximumLength(FieldLengths.SupplierNotes);
    }

    /// <summary>No other supplier of the tenant has this name, ignoring case (<c>SUPPLIER.NAME_TAKEN</c>).</summary>
    public static async Task EnsureNameFreeAsync(this IGenericRepository<Supplier> suppliers, string name, Guid? exceptId, CancellationToken ct)
    {
        var lower = name.ToLower();
        if (await suppliers.Query().AnyAsync(s => s.Name.ToLower() == lower && s.Id != exceptId, ct))
            throw new BusinessRuleException(ErrorCodes.Supplier.NameTaken,
                $"A supplier named '{name}' already exists.", ("name", name));
    }

    public static void Apply(this Supplier supplier, SaveSupplierRequest r)
    {
        supplier.Name = r.Name.Trim();
        supplier.ContactName = Clean(r.ContactName);
        supplier.Email = Clean(r.Email);
        supplier.Phone = Clean(r.Phone);
        supplier.Address = Clean(r.Address);
        supplier.Notes = Clean(r.Notes);
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
