using DiplomaManagementSystem.Application.Admin.DefenceSessions;
using DiplomaManagementSystem.Application.Admin.DefenceSessions.Dtos;
using DiplomaManagementSystem.Application.Audit.Contracts;
using DiplomaManagementSystem.Application.Departments;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Tests.Departments;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Admin;

public sealed class DefenceSessionDepartmentScopeTests : IDisposable
{
    private readonly ApplicationDbContext _dbContext;
    private readonly TestDepartmentContext _departmentContext;
    private readonly DefenceSessionService _service;
    private readonly NoOpAuditLogWriter _audit = new();
    private readonly Guid _departmentA;
    private readonly Guid _departmentB;

    public DefenceSessionDepartmentScopeTests()
    {
        DbContextOptions<ApplicationDbContext> options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _dbContext = new ApplicationDbContext(options);
        _departmentContext = new TestDepartmentContext();
        TestDepartmentAuthorizationService departmentAuthorization = new(_dbContext);
        CurrentDepartmentResolver resolver = new(
            _departmentContext,
            departmentAuthorization,
            _dbContext);

        _service = new DefenceSessionService(
            _dbContext,
            new DefenceSessionArchiveService(),
            _audit,
            resolver,
            departmentAuthorization);

        _departmentA = OrganizationTestData.SeedDepartmentAsync(_dbContext, "Факультет A", "Кафедра A").GetAwaiter().GetResult();
        _departmentB = OrganizationTestData.SeedDepartmentAsync(_dbContext, "Факультет B", "Кафедра B").GetAwaiter().GetResult();
        SeedSession(_departmentA);
        SeedSession(_departmentB);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsOnlyCurrentDepartmentSessions()
    {
        _departmentContext.CurrentDepartmentId = _departmentA;

        IReadOnlyList<DefenceSessionListItemDto> items = await _service.GetAllAsync();

        Assert.Single(items);
    }

    [Fact]
    public async Task CreateAsync_SetsDepartmentIdFromContext()
    {
        _departmentContext.CurrentDepartmentId = _departmentB;

        Guid id = await _service.CreateAsync(new DefenceSessionFormDto(null, 2027, DefenceSessionType.Master, 1));

        DefenceSession? session = await _dbContext.DefenceSessions.FindAsync(id);
        Assert.Equal(_departmentB, session!.DepartmentId);
    }

    [Fact]
    public async Task UpdateAndArchive_PersistChangesAndAudit_ThenRejectEditing()
    {
        _departmentContext.CurrentDepartmentId = _departmentA;
        Guid id = await _service.CreateAsync(new DefenceSessionFormDto(null, 2027, DefenceSessionType.Master, 1));
        await _service.UpdateAsync(id, new DefenceSessionFormDto(id, 2028, DefenceSessionType.Bachelor, 2));
        DefenceSessionFormDto? form = await _service.GetForEditAsync(id);
        Assert.NotNull(form);
        Assert.Equal(2028, form.Year);
        Assert.Equal(2, form.Semester);
        Guid actor = Guid.NewGuid();
        await _service.ArchiveAsync(id, actor);
        Assert.Equal(DefenceSessionStatus.Archived, (await _service.GetDetailsAsync(id))!.Status);
        Assert.Equal(actor, Assert.Single(_audit.Entries).PerformedById);
        await Assert.ThrowsAsync<DomainException>(() => _service.UpdateAsync(id, form));
        await Assert.ThrowsAsync<DomainException>(() => _service.ArchiveAsync(id, actor));
    }

    [Fact]
    public async Task ForeignSession_CannotBeReadOrChanged()
    {
        _departmentContext.CurrentDepartmentId = _departmentB;
        Guid id = await _service.CreateAsync(new DefenceSessionFormDto(null, 2027, DefenceSessionType.Master, 1));
        _departmentContext.CurrentDepartmentId = _departmentA;
        await Assert.ThrowsAsync<DomainException>(() => _service.GetForEditAsync(id));
        await Assert.ThrowsAsync<DomainException>(() => _service.GetDetailsAsync(id));
        await Assert.ThrowsAsync<DomainException>(() => _service.ArchiveAsync(id, Guid.NewGuid()));
        Assert.Empty(_audit.Entries);
    }

    public void Dispose() => _dbContext.Dispose();

    private void SeedSession(Guid departmentId)
    {
        _dbContext.DefenceSessions.Add(new DefenceSession
        {
            Id = Guid.NewGuid(),
            Year = 2026,
            Type = DefenceSessionType.Bachelor,
            Status = DefenceSessionStatus.Active,
            DepartmentId = departmentId,
            CreatedAt = DateTimeOffset.UtcNow,
        });
        _dbContext.SaveChanges();
    }

    private sealed class TestDepartmentAuthorizationService(ApplicationDbContext dbContext)
        : IDepartmentAuthorizationService
    {
        public Task<bool> IsSuperAdminAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<IReadOnlyList<Guid>> GetAdminDepartmentIdsAsync(
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<IReadOnlyList<Guid>> GetEmployeeDepartmentIdsAsync(
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task EnsureDepartmentAdminAccessAsync(
            Guid userId,
            Guid departmentId,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task EnsureDepartmentEmployeeAccessAsync(
            Guid userId,
            Guid departmentId,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public async Task EnsureSessionInDepartmentAsync(
            Guid sessionId,
            Guid departmentId,
            CancellationToken cancellationToken = default)
        {
            bool belongs = await dbContext.DefenceSessions
                .AsNoTracking()
                .AnyAsync(
                    session => session.Id == sessionId && session.DepartmentId == departmentId,
                    cancellationToken);

            if (!belongs)
            {
                throw new DomainException(DepartmentMessages.SessionNotInDepartment);
            }
        }
    }

    private sealed class NoOpAuditLogWriter : IAuditLogWriter
    {
        public List<AuditLogEntry> Entries { get; } = [];

        public Task WriteAsync(AuditLogEntry entry, CancellationToken cancellationToken = default) =>
            Record(entry);

        private Task Record(AuditLogEntry entry)
        {
            Entries.Add(entry);
            return Task.CompletedTask;
        }

        public Task WriteCurrentAsync(
            string entityType,
            Guid entityId,
            string action,
            string? oldValue,
            string? newValue,
            Guid? defenceSessionId,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
