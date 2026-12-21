using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.ReadModels;

public sealed record DiplomaLifecycleSnapshotDto(
    DiplomaLifecycleStatus LifecycleStatus,
    AdmissionStep? CurrentAdmissionStep,
    DateOnly? DefenceDate,
    bool AwaitingAdmissionCorrection = false);
