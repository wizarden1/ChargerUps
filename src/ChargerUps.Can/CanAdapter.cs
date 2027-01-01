namespace ChargerUps.Can;

/// <summary>What carries CAN frames to and from the computer. They have no common protocol: each one is code of its own.</summary>
public enum CanAdapter
{
    /// <summary>MEAN WELL's SBP-001 programmer.</summary>
    Sbp001,
}
