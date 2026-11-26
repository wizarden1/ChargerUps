namespace ChargerUps.Battery.Plan;

/// <summary>Lead-acid compensation is quoted per 2 V element by chargers, per block by the library.</summary>
public sealed record TempComp(double PerUnit, double? PerElement2V);
