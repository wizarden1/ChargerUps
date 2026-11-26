namespace ChargerUps.Battery.Setting;

/// <summary>Why a value is not the one wanted: an end of the range, the register step, a rule between parameters.</summary>
public enum SettingReason
{
    RangeMax,
    RangeMin,
    Step,
    Rule,
}
