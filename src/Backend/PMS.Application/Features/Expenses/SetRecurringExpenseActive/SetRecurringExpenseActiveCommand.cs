using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Expenses.SetRecurringExpenseActive;

/// <summary>Pauses (dates while paused are skipped) or resumes a recurring expense.</summary>
public record SetRecurringExpenseActiveCommand(Guid Id, bool IsActive) : IRequest<RecurringExpenseDto>;
