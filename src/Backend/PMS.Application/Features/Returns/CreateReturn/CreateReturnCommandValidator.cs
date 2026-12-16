using FluentValidation;
using PMS.Application.Features.Returns.Common;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Domain.Common;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Returns.CreateReturn;

public class CreateReturnCommandValidator : AbstractValidator<CreateReturnCommand>
{
    public CreateReturnCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Request.OrderId).NotEmpty();
        RuleFor(x => x.Request.StoreId).NotEmpty();

        RuleFor(x => x.Request.Reason)
            .Must(code => ReturnCodes.TryParse<ReturnReason>(code, out _))
            .WithMessage(x => $"Unknown return reason '{x.Request.Reason}'.")
            .WithErrorCode(ErrorCodes.Return.InvalidReason)
            .WithState(x => new Dictionary<string, object?> { ["reason"] = x.Request.Reason });
        RuleFor(x => x.Request.Note).MaximumLength(FieldLengths.ReturnNote);
        RuleFor(x => x.Request.RefundMethod)
            .Must(code => PaymentMethodCodes.TryParse(code, out _))
            .WithMessage(x => $"Unknown refund method '{x.Request.RefundMethod}'.")
            .WithErrorCode(ErrorCodes.Payment.InvalidMethod)
            .WithState(x => new Dictionary<string, object?> { ["method"] = x.Request.RefundMethod });
        RuleFor(x => x.Request.RefundMethod)
            .Must(code => !(PaymentMethodCodes.TryParse(code, out var m) && m == PaymentMethod.Points))
            .WithMessage("Money is refunded as cash, card or wallet; spent points go back by themselves.")
            .WithErrorCode(ErrorCodes.Payment.PointsNotRefundMethod);

        RuleFor(x => x.Request.Lines).NotEmpty()
            .WithMessage("A return needs at least one line.")
            .WithErrorCode(ErrorCodes.Return.LinesRequired);
        RuleFor(x => x.Request.Lines)
            .Must(lines => lines.Select(l => l.OrderLineId).Distinct().Count() == lines.Count)
            .When(x => x.Request.Lines.Count > 0)
            .WithMessage("The same sale line appears twice in the return.")
            .WithErrorCode(ErrorCodes.Return.DuplicateLine);
        RuleForEach(x => x.Request.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.OrderLineId).NotEmpty();
            line.RuleFor(l => l.Quantity).GreaterThan(0).LessThanOrEqualTo(SaleLimits.MaxLineQuantity);
            line.RuleFor(l => l.Condition)
                .Must(code => ReturnCodes.TryParse<ReturnCondition>(code, out _))
                .WithMessage(l => $"Unknown item condition '{l.Condition}'.")
                .WithErrorCode(ErrorCodes.Return.InvalidCondition)
                .WithState(l => new Dictionary<string, object?> { ["condition"] = l.Condition });
        });
    }
}
