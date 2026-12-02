using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Students;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dotnet_campus_canteen.Infrastructure.Configurations;

// Picked up automatically by ApplyConfigurationsFromAssembly in CampusCanteenDbContext.
public class StudentAccountConfiguration : IEntityTypeConfiguration<StudentAccount>
{
  public void Configure(EntityTypeBuilder<StudentAccount> builder)
  {
    builder.ToTable("StudentAccounts");
    builder.HasKey(a => a.UserId);
    builder.Property(a => a.UserId).HasMaxLength(StudentAccount.MaxUserIdLength).IsRequired();
    builder.Property(a => a.StudentId).IsRequired();
    builder.HasIndex(a => a.StudentId).IsUnique();

    // Deleting a student removes the link, so the account can create a new profile.
    builder.HasOne<Student>()
      .WithMany()
      .HasForeignKey(a => a.StudentId)
      .OnDelete(DeleteBehavior.Cascade);
  }
}
