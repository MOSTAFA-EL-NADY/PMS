using FluentValidation;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.Common;

/// <summary>Rules shared by creating and editing a customer.</summary>
internal static class CustomerRules
{
    public static void Validate<T>(this AbstractValidator<T> v, Func<T, SaveCustomerRequest> request)
    {
        v.RuleFor(x => request(x).Name).NotEmpty().MaximumLength(FieldLengths.CustomerName);
        v.RuleFor(x => request(x).Phone).MaximumLength(FieldLengths.Phone);
        v.RuleFor(x => request(x).Phone)
            .Must(phone => Customer.NormalizePhone(phone) is not null)
            .When(x => !string.IsNullOrWhiteSpace(request(x).Phone))
            .WithMessage("The phone number has no digits.")
            .WithErrorCode(ErrorCodes.Customer.PhoneInvalid);
        v.RuleFor(x => request(x).Email).MaximumLength(FieldLengths.Email).EmailAddress()
            .When(x => !string.IsNullOrWhiteSpace(request(x).Email));
        v.RuleFor(x => request(x).Notes).MaximumLength(FieldLengths.CustomerNotes);
        // Found again by phone or email — one of them is needed.
        v.RuleFor(x => request(x))
            .Must(r => !string.IsNullOrWhiteSpace(r.Phone) || !string.IsNullOrWhiteSpace(r.Email))
            .OverridePropertyName("Phone")
            .WithMessage("A customer needs a phone number or an email.")
            .WithErrorCode(ErrorCodes.Customer.ContactRequired);
    }

    /// <summary>
    /// No other customer of the tenant has this phone (same digits, <c>CUSTOMER.PHONE_TAKEN</c>) or
    /// email (ignoring case, <c>CUSTOMER.EMAIL_TAKEN</c>).
    /// </summary>
    public static async Task EnsureContactsFreeAsync(
        this IGenericRepository<Customer> customers, SaveCustomerRequest r, Guid? exceptId, CancellationToken ct)
    {
        if (Customer.NormalizePhone(r.Phone) is { } digits
            && await customers.Query().AnyAsync(c => c.PhoneDigits == digits && c.Id != exceptId, ct))
            throw new BusinessRuleException(ErrorCodes.Customer.PhoneTaken,
                $"Another customer has the phone number '{r.Phone}'.", ("phone", r.Phone!.Trim()));

        if (Clean(r.Email) is { } email)
        {
            var lower = email.ToLower();
            if (await customers.Query().AnyAsync(c => c.Email != null && c.Email.ToLower() == lower && c.Id != exceptId, ct))
                throw new BusinessRuleException(ErrorCodes.Customer.EmailTaken,
                    $"Another customer has the email '{email}'.", ("email", email));
        }
    }

    public static void Apply(this Customer customer, SaveCustomerRequest r)
    {
        customer.Name = r.Name.Trim();
        customer.Phone = Clean(r.Phone);
        customer.PhoneDigits = Customer.NormalizePhone(r.Phone);
        customer.Email = Clean(r.Email);
        customer.Notes = Clean(r.Notes);
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
