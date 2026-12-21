using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public class GameDefinitionTests
{
    [Fact] public void Generals_values() => Assert.Equal(
        new GameDefinition(GameKind.Generals, "Generals", "generalsv.exe", "INI.big", "generals",
            @"SOFTWARE\Electronic Arts\EA Games\Generals"), GameDefinition.Generals);
    [Fact] public void ZeroHour_values() => Assert.Equal(
        new GameDefinition(GameKind.ZeroHour, "Zero Hour", "generalszh.exe", "INIZH.big", "generalszh",
            @"SOFTWARE\Electronic Arts\EA Games\Command and Conquer Generals Zero Hour"), GameDefinition.ZeroHour);
    [Fact] public void AssetName_and_Other()
    {
        Assert.Equal("generalszh-weekly-2026-12-18.zip", GameDefinition.ZeroHour.AssetName("weekly-2026-12-18"));
        Assert.Same(GameDefinition.ZeroHour, GameDefinition.Generals.Other);
        Assert.Same(GameDefinition.Generals, GameDefinition.For(GameKind.Generals));
    }
}
