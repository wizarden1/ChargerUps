using ChargerUps.ModbusMap.Import;
using ChargerUps.ModbusMap.Map;
using ChargerUps.Shared.Errors;
using Xunit;

namespace ChargerUps.ModbusMap.Tests;

public sealed class ImportTests : IDisposable
{
    // As the SBP-001 program writes it, with a charge current the DRS-480-48 takes
    private const string Drs48048 = """
        Software Name=,SBP-001,
        Software Version=,V1.6_2022-12-28
        Series=,20,
        Model=,3,
        Client Name=,MEANWELL,
        Project Name=,Battery Charger,
        Stage=,3,
        CC Setting=,007.00,
        TC Setting=,000.70,
        CV Setting=,57.6,
        FV Setting=,55.2,
        CC Timeout Check=,False,
        CC Timeout=,600,
        CV Timeout Check=,True,
        CV Timeout=,600,
        FV Timeout Check=,False,
        FV Timeout=,600,
        Temperature Compensation=,1,
        Curve Define=,0,
        Curve Disable=,0,
        """;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"chargerups-import-{Guid.NewGuid():N}");

    public ImportTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string Write(string name, string text)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, text);
        return path;
    }

    [Fact]
    public void An_sbp_file_becomes_values_of_the_model_it_names_without_what_the_line_cannot_set()
    {
        var p = SbpFile.Read(DeviceMap.Load("drs"), Write("lfp.csv", Drs48048));
        Assert.Equal(["DRS-480-48"], p.Target);
        Assert.Equal("lfp", p.Name);
        var v = p.Changes.ToDictionary(c => c.Key, c => c.Value);
        Assert.Equal(
            (7.0, 0.7, 57.6, 55.2),
            ((double)v["CURVE_CC"], (double)v["CURVE_TC"], (double)v["CURVE_CV"], (double)v["CURVE_FV"])
        );
        Assert.Equal(600.0, (double)v["CURVE_CV_TIMEOUT"]);
        Assert.Equal(("-3mV", "custom"), ((string)v["CURVE_CONFIG.TCS"], (string)v["CURVE_CONFIG.CUVS"]));
        Assert.Equal(("off", "on"), ((string)v["CURVE_CONFIG.CCTOE"], (string)v["CURVE_CONFIG.CVTOE"]));
        // Stages and the curve mode come from the unit's DIP switches
        Assert.DoesNotContain("CURVE_CONFIG.STGS", v.Keys);
        Assert.DoesNotContain("CURVE_CONFIG.CUVE", v.Keys);
        Assert.Equal(["import.not-writable", "import.not-writable"], p.Notes.Select(n => n.Id));
    }

    [Fact]
    public void A_value_the_map_has_no_word_for_is_left_out_with_a_note()
    {
        var p = SbpFile.Read(
            DeviceMap.Load("drs"),
            Write("x.csv", Drs48048.Replace("Curve Define=,0,", "Curve Define=,7,"))
        );
        Assert.DoesNotContain(p.Changes, c => c.Key == "CURVE_CONFIG.CUVS");
        Assert.Contains(p.Notes, n => n.Id == "import.unknown-value");
    }

    [Theory]
    [InlineData("Software Name=,Other,\nSeries=,20,\nModel=,3,", "import.not-sbp")]
    [InlineData("Software Name=,SBP-001,\nSeries=,18,\nModel=,3,", "import.unknown-model")]
    public void A_file_of_another_program_or_model_is_refused(string text, string id) =>
        Assert.Equal(
            id,
            Assert
                .Throws<ChargerUpsException>(() => SbpFile.Read(DeviceMap.Load("drs"), Write("x.csv", text)))
                .Phrase.Id
        );
}
