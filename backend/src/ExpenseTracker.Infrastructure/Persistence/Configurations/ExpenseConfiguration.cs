using ExpenseTracker.Domain.Entities;
using ExpenseTracker.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ExpenseTracker.Infrastructure.Persistence.Configurations;

public class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> builder)
    {
        builder.ToTable("expenses", t =>
            t.HasCheckConstraint("ck_expenses_amount_positive", "\"Amount\" > 0"));

        builder.HasKey(e => e.ExpenseId);
        builder.Property(e => e.ExpenseId).ValueGeneratedNever();

        builder.Property(e => e.Title).HasMaxLength(150).IsRequired();
        builder.Property(e => e.Description).HasMaxLength(500);
        builder.Property(e => e.Notes).HasMaxLength(1000);
        builder.Property(e => e.Amount).HasPrecision(12, 2);
        builder.Property(e => e.PaymentMethod).HasConversion<string>().HasMaxLength(30);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.Category)
            .WithMany(c => c.Expenses)
            .HasForeignKey(e => e.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        // Every query filters by user first, then usually by date.
        builder.HasIndex(e => new { e.UserId, e.ExpenseDate });
        builder.HasIndex(e => new { e.UserId, e.CategoryId });
    }
}
