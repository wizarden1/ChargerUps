namespace ChargerUps.Shared.Catalog;

/// <summary>Fields of one register shown together, e.g. the raised flags of a status register.</summary>
public sealed record CatalogGroup(string Name, string? Label, string? Section);
