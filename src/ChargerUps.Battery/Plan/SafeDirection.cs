namespace ChargerUps.Battery.Plan;

/// <summary>The direction a charger limit may move a value without harming the battery.</summary>
public enum SafeDirection
{
    Down,
    Up,
    Either,
}
