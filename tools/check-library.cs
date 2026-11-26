#:project ../src/ChargerUps.Battery/ChargerUps.Battery.csproj
// The maps load by reflection; a file-based app turns it off for native publishing unless told otherwise
#:property PublishAot=false

// Checks the cell library after editing it by hand: one line per problem, nothing when all is well.
// Run from the repository root: dotnet run tools/check-library.cs [-- FOLDER]
using ChargerUps.Battery.Library;

var problems = CellLibrary.Check(args.Length > 0 ? args[0] : null);
foreach (var p in problems)
{
    Console.WriteLine($"{Path.GetFileName(p.File)}: {p.Id}: {p.Problem}");
}
return problems.Count == 0 ? 0 : 1;
