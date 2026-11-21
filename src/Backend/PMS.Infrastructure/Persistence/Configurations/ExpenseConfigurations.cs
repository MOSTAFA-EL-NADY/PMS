using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PMS.Domain.Common;
using PMS.Domain.Entities;

namespace PMS.Infrastructure.Persistence.Configurations;

public class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> b)
    {
        b.ToTable("Expenses", t => t.HasCheckConstraint("CK_Expenses_Amount", "\"Amount\" > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Amount).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.Category).IsRequired().HasMaxLength(FieldLengths.ExpenseCategory);
        b.Property(x => x.Note).HasMaxLength(FieldLengths.ExpenseNote);

        // Optional composite FKs: PostgreSQL skips the check while StoreId / RecurringExpenseId is NULL.
        b.HasOne(x => x.Store).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.StoreId })
            .HasPrincipalKey(s => new { s.TenantID, s.Id })
            .OnDelete(DeleteBehavior.Restrict);
        // Restrict, not SetNull: a composite SetNull would null TenantID too. Deleting a recurring
        // expense unlinks its expenses first (DeleteRecurringExpenseCommandHandler).
        b.HasOne(x => x.RecurringExpense).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.RecurringExpenseId })
            .HasPrincipalKey(r => new { r.TenantID, r.Id })
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.TenantID, x.Date }).IsDescending(false, true);
        b.HasIndex(x => new { x.TenantID, x.StoreId });
        // Each due date of a recurring expense becomes one expense, however often catch-up runs.
        b.HasIndex(x => new { x.TenantID, x.RecurringExpenseId, x.Date })
            .IsUnique()
            .HasFilter("\"RecurringExpenseId\" IS NOT NULL");
    }
}

public class RecurringExpenseConfiguration : IEntityTypeConfiguration<RecurringExpense>
{
    public void Configure(EntityTypeBuilder<RecurringExpense> b)
    {
        b.ToTable("RecurringExpenses", t =>
        {
            t.HasCheckConstraint("CK_RecurringExpenses_Amount", "\"Amount\" > 0");
            t.HasCheckConstraint("CK_RecurringExpenses_EndDate", "\"EndDate\" IS NULL OR \"EndDate\" >= \"StartDate\"");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Amount).HasPrecision(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale);
        b.Property(x => x.Category).IsRequired().HasMaxLength(FieldLengths.ExpenseCategory);
        b.Property(x => x.Note).HasMaxLength(FieldLengths.ExpenseNote);

        b.HasOne(x => x.Store).WithMany()
            .HasForeignKey(x => new { x.TenantID, x.StoreId })
            .HasPrincipalKey(s => new { s.TenantID, s.Id })
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.TenantID, x.IsActive });
        b.HasIndex(x => new { x.TenantID, x.StoreId });
    }
}
