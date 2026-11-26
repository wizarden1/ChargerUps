namespace ChargerUps.Shared.Catalog;

/// <summary>What a charger parameter is for the battery: a point of the charge curve, a stage timeout, the discharge cut-off.</summary>
public enum ChargerRole
{
    ChargeCurrent,
    BoostVoltage,
    FloatVoltage,
    TaperCurrent,
    CcTimeout,
    CvTimeout,
    FloatTimeout,
    CutoffVoltage,
}
