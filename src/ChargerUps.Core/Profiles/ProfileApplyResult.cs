using ChargerUps.Core.Plan;
using ChargerUps.Shared.Text;

namespace ChargerUps.Core.Profiles;

public sealed record ProfileApplyResult(
    IReadOnlyList<WriteRow> Rows,
    IReadOnlyList<Phrase> Warnings,
    string? BackupFile,
    bool Rollback
);
