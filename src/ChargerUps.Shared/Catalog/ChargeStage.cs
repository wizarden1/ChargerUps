using System.Diagnostics.CodeAnalysis;

namespace ChargerUps.Shared.Catalog;

/// <summary>Where the charger is: a stage of the curve, or the battery feeding the load.</summary>
public enum ChargeStage
{
    Cc,
    Cv,

    [SuppressMessage("Naming", "CA1720", Justification = "Float is the name of the charging stage, not the type")]
    Float,
    Discharge,
}
