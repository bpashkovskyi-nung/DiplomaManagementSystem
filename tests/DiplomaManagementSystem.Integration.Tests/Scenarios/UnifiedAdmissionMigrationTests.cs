using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Testcontainers.PostgreSql;

namespace DiplomaManagementSystem.Integration.Tests.Scenarios;

public sealed class UnifiedAdmissionMigrationTests
{
    [Fact]
    public async Task Migrate_LegacyAdmissionSteps_PreservesHistoryAndDocuments()
    {
        await using PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:16-alpine")
            .WithDatabase("admission_migration_test")
            .WithUsername("test")
            .WithPassword("test")
            .Build();
        await postgres.StartAsync();
        DbContextOptions<ApplicationDbContext> options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(postgres.GetConnectionString())
            .Options;
        await using ApplicationDbContext db = new(options);
        await db.GetService<IMigrator>().MigrateAsync("20261210123643_AddAwaitingAdmissionCorrection");

        Guid diplomaId = Guid.NewGuid();
        Guid attemptId = Guid.NewGuid();
        Guid documentId = Guid.NewGuid();
        Guid studentId = Guid.NewGuid();
        Guid sessionId = Guid.NewGuid();
        List<(Guid Id, DiplomaLifecycleStatus Status)> expected = [];
        DiplomaLifecycleStatus[] pending =
        [
            DiplomaLifecycleStatus.AwaitingSupervisorFeedback, DiplomaLifecycleStatus.AwaitingFormattingReview,
            DiplomaLifecycleStatus.AwaitingAntiPlagiarismClearance, DiplomaLifecycleStatus.AwaitingReviewerAssignment,
            DiplomaLifecycleStatus.AwaitingExternalReview,
        ];
        DiplomaLifecycleStatus[] correction =
        [
            DiplomaLifecycleStatus.SupervisorFeedbackCorrection, DiplomaLifecycleStatus.FormattingReviewCorrection,
            DiplomaLifecycleStatus.AntiPlagiarismClearanceCorrection, (DiplomaLifecycleStatus)16,
            DiplomaLifecycleStatus.ExternalReviewCorrection,
        ];
        // Only this disposable container is used. Legacy rows need no identity graph for the migration.
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await db.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica");
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO diplomas ("Id", "DefenceSessionId", "StudentId", "SupervisorAssignmentStatus",
                    "ReviewAssignmentStatus", "LifecycleStatus", "AdmissionStatus", "RowVersion",
                    "CreatedAt", "UpdatedAt", "CurrentAdmissionStep", "AwaitingAdmissionCorrection")
                VALUES ({diplomaId}, {sessionId}, {studentId}, 0, 0, 5, 0, 0, now(), now(), 1, true)
                """);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO diploma_admission_step_attempts
                    ("Id", "DiplomaId", "Step", "AttemptNumber", "Outcome", "Comment", "RecordedById", "RecordedAt", "IsSecretaryOverride")
                VALUES ({attemptId}, {diplomaId}, 1, 1, 1, 'Правки', {studentId}, now(), false)
                """);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO diploma_documents
                    ("Id", "DiplomaId", "Kind", "VersionNumber", "StorageFileId", "FileName", "MimeType",
                     "SizeBytes", "UploadedById", "UploadedAt", "AdmissionStepAttemptId")
                VALUES ({documentId}, {diplomaId}, 1, 1, 'test-file', 'test.pdf', 'application/pdf',
                    10, {studentId}, now(), {attemptId})
                """);
            for (short step = 0; step < pending.Length; step++)
            {
                foreach (bool needsCorrection in new[] { false, true })
                {
                    Guid id = Guid.NewGuid();
                    Guid student = Guid.NewGuid();
                    expected.Add((id, needsCorrection ? correction[step] : pending[step]));
                    await db.Database.ExecuteSqlInterpolatedAsync($"""
                        INSERT INTO diplomas ("Id", "DefenceSessionId", "StudentId", "SupervisorAssignmentStatus",
                            "ReviewAssignmentStatus", "LifecycleStatus", "AdmissionStatus", "RowVersion",
                            "CreatedAt", "UpdatedAt", "CurrentAdmissionStep", "AwaitingAdmissionCorrection")
                        VALUES ({id}, {sessionId}, {student}, 0, 0, 5, 0, 0, now(), now(), {step}, {needsCorrection})
                        """);
                }
            }
            await transaction.CommitAsync();
        }

        await db.GetService<IMigrator>().MigrateAsync("20261221092621_RemoveDiplomaAdmissionStatus");
        var diploma = await db.Diplomas.AsNoTracking().SingleAsync(item => item.Id == diplomaId);
        Assert.Equal(DiplomaLifecycleStatus.FormattingReviewCorrection, diploma.LifecycleStatus);
        var attempt = await db.DiplomaAdmissionStepAttempts.AsNoTracking().SingleAsync(item => item.Id == attemptId);
        Assert.Equal(diplomaId, attempt.DiplomaId);
        Assert.Equal(CheckpointOutcome.NotApproved, attempt.Outcome);
        Assert.Equal("Правки", attempt.Comment);
        var document = await db.DiplomaDocuments.AsNoTracking().SingleAsync(item => item.Id == documentId);
        Assert.Equal(diplomaId, document.DiplomaId);
        Assert.Equal(attemptId, document.AdmissionStepAttemptId);
        Assert.Equal("test-file", document.StorageFileId);
        foreach ((Guid id, DiplomaLifecycleStatus status) in expected)
        {
            Assert.Equal(status, await db.Diplomas.Where(item => item.Id == id)
                .Select(item => item.LifecycleStatus).SingleAsync());
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Migrate_LegacyDocumentsInProgressWithMissingOrInvalidStep_PreservesOrRejects(bool missingStep)
    {
        await using PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:16-alpine")
            .WithDatabase("invalid_admission_migration_test")
            .WithUsername("test")
            .WithPassword("test")
            .Build();
        await postgres.StartAsync();
        DbContextOptions<ApplicationDbContext> options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(postgres.GetConnectionString())
            .Options;
        await using ApplicationDbContext db = new(options);
        await db.GetService<IMigrator>().MigrateAsync("20261210123643_AddAwaitingAdmissionCorrection");
        Guid id = Guid.NewGuid();
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await db.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica");
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO diplomas ("Id", "DefenceSessionId", "StudentId", "SupervisorAssignmentStatus",
                    "ReviewAssignmentStatus", "LifecycleStatus", "AdmissionStatus", "RowVersion",
                    "CreatedAt", "UpdatedAt", "CurrentAdmissionStep", "AwaitingAdmissionCorrection")
                VALUES ({id}, {Guid.NewGuid()}, {Guid.NewGuid()}, 0, 0, 5, 0, 0, now(), now(), CASE WHEN {missingStep} THEN NULL ELSE 9 END, false)
                """);
            await transaction.CommitAsync();
        }

        if (missingStep)
        {
            await db.Database.MigrateAsync();
            var diploma = await db.Diplomas.AsNoTracking().SingleAsync(item => item.Id == id);
            Assert.Equal((DiplomaLifecycleStatus)5, diploma.LifecycleStatus);
        }
        else
        {
            var error = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Database.MigrateAsync());
            Assert.Contains("Invalid admission step", error.MessageText);
            var status = await db.Database.SqlQueryRaw<short>("SELECT \"LifecycleStatus\" AS \"Value\" FROM diplomas").SingleAsync();
            Assert.Equal((short)5, status);
        }
    }
}

public sealed class RemoveAdmissionStatusMigrationTests
{
    [Theory]
    [InlineData(7, 1, true)]
    [InlineData(4, 0, true)]
    [InlineData(7, 0, false)]
    [InlineData(4, 1, false)]
    [InlineData(99, 0, false)]
    [InlineData(4, 9, false)]
    public async Task Migration_StatusPair_ValidatesAndRestoresAdmissionStatus(short lifecycle, short admission, bool valid)
    {
        await using PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:16-alpine")
            .WithDatabase("status_migration_test").WithUsername("test").WithPassword("test").Build();
        await postgres.StartAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(postgres.GetConnectionString()).Options;
        await using ApplicationDbContext db = new(options);
        IMigrator migrator = db.GetService<IMigrator>();
        const string previous = "20261220114538_UnifyDiplomaLifecycleStatus";
        await migrator.MigrateAsync(previous);
        Guid id = Guid.NewGuid();
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await db.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica");
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO diplomas ("Id", "DefenceSessionId", "StudentId", "SupervisorAssignmentStatus",
                    "ReviewAssignmentStatus", "LifecycleStatus", "AdmissionStatus", "RowVersion",
                    "CreatedAt", "UpdatedAt")
                VALUES ({id}, {Guid.NewGuid()}, {Guid.NewGuid()}, 0, 0, {lifecycle}, {admission}, 0, now(), now())
                """);
            await transaction.CommitAsync();
        }
        if (!valid)
        {
            var error = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Database.MigrateAsync());
            Assert.Contains("Ambiguous diploma admission status", error.MessageText);
            return;
        }
        await db.Database.MigrateAsync();
        Assert.Equal((DiplomaLifecycleStatus)lifecycle, await db.Diplomas.Where(d => d.Id == id)
            .Select(d => d.LifecycleStatus).SingleAsync());
        await migrator.MigrateAsync(previous);
        short restored = await db.Database.SqlQueryRaw<short>("SELECT \"AdmissionStatus\" AS \"Value\" FROM diplomas").SingleAsync();
        Assert.Equal(admission, restored);
    }
}

public sealed class ReviewerCorrectionGuardTests
{
    [Theory]
    [InlineData(11, true)]
    [InlineData(15, true)]
    [InlineData(16, false)]
    public async Task Migrate_LifecycleStatus_GuardsRemovedValue(short status, bool valid)
    {
        await using PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:16-alpine")
            .WithDatabase("reviewer_guard_test").WithUsername("test").WithPassword("test").Build();
        await postgres.StartAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(postgres.GetConnectionString()).Options;
        await using ApplicationDbContext db = new(options);
        await db.GetService<IMigrator>().MigrateAsync("20261221092621_RemoveDiplomaAdmissionStatus");
        Guid id = Guid.NewGuid();
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await db.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica");
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO diplomas ("Id", "DefenceSessionId", "StudentId", "SupervisorAssignmentStatus",
                    "ReviewAssignmentStatus", "LifecycleStatus", "RowVersion", "CreatedAt", "UpdatedAt")
                VALUES ({id}, {Guid.NewGuid()}, {Guid.NewGuid()}, 0, 0, {status}, 0, now(), now())
                """);
            await transaction.CommitAsync();
        }
        if (!valid)
        {
            var error = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Database.MigrateAsync());
            Assert.Contains("ReviewerAssignmentCorrection (16)", error.MessageText);
        }
        else
        {
            await db.Database.MigrateAsync();
        }
        short preserved = await db.Database.SqlQueryRaw<short>("SELECT \"LifecycleStatus\" AS \"Value\" FROM diplomas").SingleAsync();
        Assert.Equal(status, preserved);
    }
}
