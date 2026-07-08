using UserScenarioTray.Scenarios;
using Xunit;

namespace UserScenarioTray.Tests;

public class ScenarioMappingTests
{
    [Theory]
    [InlineData(ScenarioMap.ShiftTurbo, UserScenario.ExtremePerformance)]
    [InlineData(ScenarioMap.ShiftSport, UserScenario.ExtremePerformance)]
    [InlineData(ScenarioMap.ShiftComfort, UserScenario.Balanced)]
    [InlineData(ScenarioMap.ShiftEco, UserScenario.EcoSilent)]
    [InlineData((byte)0x80, UserScenario.Unknown)] // "unspecified" per msi-ec
    [InlineData((byte)0x00, UserScenario.Unknown)]
    [InlineData((byte)0xFF, UserScenario.Unknown)]
    public void FromEc_maps_shift_mode_byte(byte shiftMode, UserScenario expected)
    {
        Assert.Equal(expected, ScenarioMap.FromEc(shiftMode));
    }

    [Fact]
    public void DisplayName_is_defined_for_every_scenario()
    {
        foreach (UserScenario scenario in Enum.GetValues<UserScenario>())
        {
            Assert.False(string.IsNullOrWhiteSpace(ScenarioMap.DisplayName(scenario)));
        }
    }

    [Fact]
    public void Register_addresses_match_conf_g2_10()
    {
        Assert.Equal(0xD2, ScenarioMap.ShiftModeAddress);
        Assert.Equal(0xEB, ScenarioMap.SuperBatteryAddress);
        Assert.Equal(0xD4, ScenarioMap.FanModeAddress);
    }

    [Theory]
    [InlineData(UserScenario.ExtremePerformance, ScenarioMap.ShiftTurbo, false, ScenarioMap.McModeExtreme)]
    [InlineData(UserScenario.Balanced, ScenarioMap.ShiftComfort, false, ScenarioMap.McModeBalanced)]
    [InlineData(UserScenario.EcoSilent, ScenarioMap.ShiftEco, true, ScenarioMap.McModeEcoSilent)]
    public void TryGetPreset_returns_captured_register_values(
        UserScenario scenario, byte expectedShift, bool expectedSuperBattery, int expectedMcMode)
    {
        Assert.True(ScenarioMap.TryGetPreset(scenario, out ScenarioMap.ScenarioPreset preset));
        Assert.Equal(expectedShift, preset.ShiftMode);
        Assert.Equal(expectedSuperBattery, preset.SuperBattery);
        Assert.Equal(expectedMcMode, preset.McMode);
    }

    [Fact]
    public void MsiCenter_mode_values_match_phase_a_capture()
    {
        Assert.Equal(1, ScenarioMap.McModeExtreme);
        Assert.Equal(2, ScenarioMap.McModeBalanced);
        Assert.Equal(4, ScenarioMap.McModeEcoSilent);
    }

    [Theory]
    [InlineData(UserScenario.Unknown)]
    [InlineData(UserScenario.SuperBattery)]
    public void TryGetPreset_returns_false_for_non_switchable_scenarios(UserScenario scenario)
    {
        Assert.False(ScenarioMap.TryGetPreset(scenario, out _));
    }

    [Theory]
    [InlineData(UserScenario.ExtremePerformance)]
    [InlineData(UserScenario.Balanced)]
    [InlineData(UserScenario.EcoSilent)]
    public void Preset_shift_mode_round_trips_through_FromEc(UserScenario scenario)
    {
        Assert.True(ScenarioMap.TryGetPreset(scenario, out ScenarioMap.ScenarioPreset preset));
        Assert.Equal(scenario, ScenarioMap.FromEc(preset.ShiftMode));
    }
}
