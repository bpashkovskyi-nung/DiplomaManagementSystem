using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DiplomaManagementSystem.Infrastructure.Persistence.Configurations;

internal sealed class EmployeeGroupWorkloadLimitConfiguration : IEntityTypeConfiguration<EmployeeGroupWorkloadLimit>
{
    public void Configure(EntityTypeBuilder<EmployeeGroupWorkloadLimit> builder)
    {
        builder.ToTable("employee_group_workload_limits");

        builder.HasKey(limit => limit.Id);

        builder.HasIndex(limit => new { limit.StudyGroupId, limit.EmployeeId })
            .IsUnique();

        builder.HasOne(limit => limit.StudyGroup)
            .WithMany()
            .HasForeignKey(limit => limit.StudyGroupId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(limit => limit.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
