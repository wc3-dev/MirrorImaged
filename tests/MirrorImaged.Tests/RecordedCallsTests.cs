using System.Reflection;
using MirrorImaged.Natives;

namespace MirrorImaged.Tests;

/// <summary>
/// The call of a Recorded native, or of one marked <see cref="NativeAttribute.KeepCalls"/>, goes in
/// <see cref="Simulation.RecordedCalls"/>, with its step and arguments, and not in the log (D98, D820).
/// </summary>
public sealed class RecordedCallsTests : IDisposable
{
    readonly TestMaps _maps = new();

    public void Dispose() => _maps.Dispose();

    Simulation Load(string main) => Simulation.Load(_maps.Build($"function config() end\nfunction main()\n{main}\nend\n"), "");

    // The 356 natives whose calls 1.0.1 kept, read from its source and not from the levels: taking one out breaks the
    // tests that look for its calls. Add a native here when its calls start being kept.
    static readonly string[] Kept = """
        AddDefenders AddGuardPost AddIndicator AddUnitAnimationProperties AddUnitToAllStock AddUnitToStock
        AddWeatherEffect AttachSoundToUnit AutomationSetTestType AutomationTestEnd AutomationTestStart
        AutomationTestingFinished BlzCameraSetupSetCameraType BlzChangeMinimapTerrainTex BlzDisplayChatMessage
        BlzEnableCursor BlzEnableUIAutoPosition BlzEndRecording BlzFrameCageMouse BlzFrameSetAbsPoint BlzFrameSetFocus
        BlzFrameSetFont BlzFrameSetModel BlzFrameSetPoint BlzFrameSetSpriteAnimate BlzFrameSetTextAlignment
        BlzFrameSetTextColor BlzFrameSetTexture BlzFrameSetVertexColor BlzHideCinematicPanels BlzHideOriginFrames
        BlzLockHUDScale BlzPauseThematicMusicOnFocusLost BlzPlayModelCinematicGameAtPosition BlzPlaySpecialEffect
        BlzPlaySpecialEffectWithTimeScale BlzQueueSpecialEffectAnimation BlzRemoveEffect BlzResetSpecialEffectMatrix
        BlzResetUnitTalents BlzSetCinematicEnabledDE BlzSetHDWaterColor BlzSetHDWaterColorOverride
        BlzSetHDWaterEdgeSoftness BlzSetHDWaterEmissivity BlzSetHDWaterEnvMapStrength BlzSetHDWaterMaxOpacity
        BlzSetHDWaterMinOpacity BlzSetHDWaterReflectivity BlzSetHDWaterVertexDisplacement BlzSetHDWaterWaveStrength
        BlzSetItemColor BlzSetMousePos BlzSetSingleDoodadAnimation BlzSetSingleDoodadColor BlzSetSpecialEffectAlpha
        BlzSetSpecialEffectAnimation BlzSetSpecialEffectAnimationBlendTime BlzSetSpecialEffectColor
        BlzSetSpecialEffectColorByPlayer BlzSetSpecialEffectMatrixScale BlzSetSpecialEffectOrientation
        BlzSetSpecialEffectPitch BlzSetSpecialEffectRoll BlzSetSpecialEffectTime BlzSetSpecialEffectTimeScale
        BlzSetSpecialEffectYaw BlzSetTerrainFogColor BlzSetTerrainFogDensity BlzSetTerrainFogDrawOverSky
        BlzSetTerrainFogHeightEnd BlzSetTerrainFogHeightStart BlzSetTerrainFogLinearEnd BlzSetTerrainFogLinearStart
        BlzSetTerrainFogMaxLinearDensity BlzSetTerrainFogStyle BlzSetTerrainFogZEnd BlzSetTerrainFogZStart
        BlzSetThematicMusicAbsoluteVolume BlzSetUnitSkin BlzShowSkyBox BlzShowTerrain BlzShowUnitTeamGlow
        BlzSpecialEffectAddSubAnimation BlzSpecialEffectClearSubAnimations BlzSpecialEffectRemoveSubAnimation
        BlzStartRecording BlzTextAreaFrameSetAutoScroll BlzUnlockHUDScale CachePlayerHeroData CameraSetSmoothingFactor
        CaptainVsPlayer CaptainVsUnits Cheat ClearMapMusic ClearTextMessages CreateCommandButtonEffect
        CreateDefeatCondition CreateImage CreateLearnCommandButtonEffect CreateMinimapIcon CreateMinimapIconAtLoc
        CreateMinimapIconOnUnit CreateTextTag CreateTrackable CreateUbersplat CreateUpgradeCommandButtonEffect
        CripplePlayer DebugFI DebugS DebugUnitID DefeatConditionSetDescription DestroyCommandButtonEffect
        DestroyDefeatCondition DestroyEffect DestroyImage DestroyLeaderboard DestroyMinimapIcon DestroyMultiboard
        DestroyTextTag DestroyUbersplat DisablePathing DisableRestartMission DisplayLoadDialog DisplayText
        DisplayTextI DisplayTextII DisplayTextIII DisplayTextToPlayer DisplayTimedTextFromPlayer
        DisplayTimedTextToPlayer DoNotSaveReplay EnableDragSelect EnableMinimapFilterButtons EnableOcclusion
        EnablePreSelect EnableSelect EnableUserControl EnableUserUI EnableWeatherEffect EnableWorldFogBoundary
        EndCinematicScene EndThematicMusic FillGuardPosts FinishUbersplat FlashQuestDialogButton
        ForceCampaignSelectScreen ForceCinematicSubtitles ForceQuestDialogUpdate ForceUICancel ForceUIKey
        GroupTimedLife LeaderboardSetItemLabelColor LeaderboardSetItemStyle LeaderboardSetItemValueColor
        LeaderboardSetLabelColor LeaderboardSetSizeByItemCount LeaderboardSetStyle LeaderboardSetValueColor
        LoadZepWave MultiboardReleaseItem MultiboardSetItemIcon MultiboardSetItemStyle MultiboardSetItemValue
        MultiboardSetItemValueColor MultiboardSetItemWidth MultiboardSetItemsIcon MultiboardSetItemsStyle
        MultiboardSetItemsValue MultiboardSetItemsValueColor MultiboardSetItemsWidth MultiboardSetTitleTextColor
        MultiboardSuppressDisplay NewSoundEnvironment PingMinimap PingMinimapEx PlayCinematic PlayModelCinematic
        PlayMusic PlayMusicEx PlayThematicMusic PlayThematicMusicEx PreloadEnd PreloadEndEx PreloadGenStart
        PreloadRefresh PreloadStart PurchaseZeppelin QueueDestructableAnimation QueueUnitAnimation
        RegisterStackedSound RemoveInjuries RemoveSiege RemoveUnitFromAllStock RemoveUnitFromStock RemoveWeatherEffect
        ResetTerrainFog ResetUbersplat ResetUnitLookAt ResumeMusic ReturnGuardPosts SaveGame SaveGameCheckpoint
        SetAllItemTypeSlots SetAllUnitTypeSlots SetAltMinimapIcon SetAmphibious SetCameraQuickPosition SetCampaignAI
        SetCampaignAvailable SetCampaignMenuRace SetCampaignMenuRaceEx SetCaptainChanges SetCineFilterBlendMode
        SetCineFilterDuration SetCineFilterEndColor SetCineFilterEndUV SetCineFilterStartColor SetCineFilterStartUV
        SetCineFilterTexMapFlags SetCineFilterTexture SetCinematicAudio SetCinematicScene SetDayNightModels
        SetDefendPlayer SetDestructableAnimation SetDestructableAnimationSpeed SetDestructableColor
        SetDestructableVertexColor SetDoodadAnimation SetDoodadAnimationRect SetDoodadColor SetDoodadColorRect
        SetEdCinematicAvailable SetEnemyStartLocPrio SetEnemyStartLocPrioCount SetGroupsFlee SetHDWaterParams
        SetHDWaterParamsEx SetHeroesBuyItems SetHeroesFlee SetHeroesTakeItems SetIgnoreInjured SetImageAboveWater
        SetImageColor SetImageConstantHeight SetImagePosition SetImageRender SetImageRenderAlways SetImageType
        SetIntroShotModel SetIntroShotText SetItemColor SetItemTypeSlots SetMapDescription SetMapMusic SetMapName
        SetMaxCheckpointSaves SetMeleeAI SetMinimapIconOrphanDestroy SetMinimapIconVisible SetMissionAvailable
        SetMusicPlayPosition SetMusicVolume SetNewHeroes SetOpCinematicAvailable SetPeonsRepair SetPlayerOnScoreScreen
        SetPlayerRaceSkin SetPlayerUnitsOwner SetPortraitLight SetRandomPaths SetReplacementCount
        SetReservedLocalHeroButtons SetSkyModel SetSlowChopping SetSmartArtillery SetSoundChannel SetSoundConeAngles
        SetSoundConeOrientation SetSoundDistanceCutoff SetSoundDistances SetSoundDuration SetSoundParamsFromLabel
        SetSoundPosition SetSoundVelocity SetSoundVolume SetStagePoint SetTargetHeroes SetTerrainFog SetTerrainFogEx
        SetTerrainFogExV SetTextTagAge SetTextTagColor SetTextTagFadepoint SetTextTagLifespan SetTextTagPermanent
        SetTextTagPos SetTextTagPosUnit SetTextTagSuspended SetTextTagText SetTextTagVelocity SetTextTagVisibility
        SetThematicMusicPlayPosition SetThematicMusicVolume SetTutorialCleared SetUbersplatRender
        SetUbersplatRenderAlways SetUnitAnimation SetUnitAnimationByIndex SetUnitAnimationWithRarity SetUnitBlendTime
        SetUnitColor SetUnitFog SetUnitLookAt SetUnitScale SetUnitTimeScale SetUnitTypeSlots SetUnitVertexColor
        SetUnitsFlee SetWatchMegaTargets SetWaterBaseColor SetWaterDeforms ShiftTownSpot ShowDestructable ShowImage
        ShowInterface ShowUbersplat StopGathering StopMusic SuicidePlayer SuicidePlayerUnits SuicideUnit SuicideUnitEx
        SyncSelections SyncStoredBoolean SyncStoredInteger SyncStoredReal SyncStoredString SyncStoredUnit
        TerrainDeformRandom TerrainDeformRipple TerrainDeformWave TimerDialogSetRealTimeRemaining TimerDialogSetSpeed
        TimerDialogSetTimeColor TimerDialogSetTitle TimerDialogSetTitleColor TriggerSyncReady TriggerSyncStart
        UnitAddIndicator UnitSetUsesAltIcon UnregisterStackedSound Unsummon VolumeGroupReset VolumeGroupSetVolume
        """.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    // Those that were Recorded in 1.0.1 and are Close now
    static readonly string[] KeptClose =
    [
        "AddWeatherEffect", "BlzChangeMinimapTerrainTex", "CreateImage", "CreateMinimapIcon", "CreateTextTag",
        "DestroyImage", "DestroyTextTag", "SetTextTagLifespan",
    ];

    static IEnumerable<string> Natives(Func<NativeAttribute, bool> which) => typeof(GameNatives).GetMethods()
        .Where(method => method.GetCustomAttribute<NativeAttribute>() is { } native && which(native))
        .Select(method => method.Name).Order(StringComparer.Ordinal);

    // Calls each native with a default for every argument, whatever it answers
    static string Calls(IEnumerable<string> names) => string.Join('\n', names.Select(name =>
        $"pcall({name}{string.Concat(typeof(GameNatives).GetMethod(name)!.GetParameters().Select(p => ", " + Default(p)))})"));

    static string Default(ParameterInfo parameter) =>
        parameter.ParameterType == typeof(int) || parameter.ParameterType == typeof(float) ? "0"
        : parameter.ParameterType == typeof(bool) ? "false"
        : parameter.ParameterType == typeof(string) ? "''"
        : "nil";

    [Fact]
    public void The_natives_whose_calls_are_kept_are_those_of_1_0_1()
    {
        Assert.Equal(356, Kept.Length);
        Assert.Equal(Kept, Natives(native => native.Level == Level.Recorded || native.KeepCalls));
        Assert.Equal(KeptClose, Natives(native => native.KeepCalls));
        Assert.Equal(KeptClose, Natives(native => native is { KeepCalls: true, Level: Level.Close }));
    }

    [Fact]
    public void Every_native_whose_calls_1_0_1_kept_writes_a_record_of_its_call()
    {
        using var simulation = Load(Calls(Kept));

        Assert.Equal(Kept, simulation.RecordedCalls.Select(call => call.Native));
    }

    [Fact]
    public void The_natives_that_went_from_Recorded_to_Close_still_write_a_record_of_their_calls()
    {
        using var simulation = Load(Calls(KeptClose));

        Assert.Equal(KeptClose, simulation.RecordedCalls.Select(call => call.Native));
        Assert.Empty(simulation.Log);
    }

    [Fact]
    public void An_ordinary_Close_native_writes_no_record_of_its_call()
    {
        var native = typeof(GameNatives).GetMethod("CreateQuest")!.GetCustomAttribute<NativeAttribute>()!;
        Assert.Equal((Level.Close, false), (native.Level, native.KeepCalls));

        using var simulation = Load("print(CreateQuest() ~= nil) DestroyTextTag(CreateTextTag())");

        Assert.Equal(["CreateTextTag", "DestroyTextTag"], simulation.RecordedCalls.Select(call => call.Native));
        Assert.Contains(simulation.Log, line => line.EndsWith("true"));
    }

    [Fact]
    public void A_record_holds_the_step_and_the_arguments_and_the_log_doesnt()
    {
        using var simulation = Load("""
            SetMapName("Arena")
            TimerStart(CreateTimer(), 0.5, false, function() SetEnemyStartLocPrio(1, 2, 3, MAP_LOC_PRIO_HIGH) end)
            """);

        simulation.Advance(TimeSpan.FromSeconds(1));

        Assert.Collection(simulation.RecordedCalls,
            call =>
            {
                Assert.Equal((0L, "SetMapName"), (call.Step, call.Native));
                Assert.Equal(["Arena"], call.Arguments);
            },
            call =>
            {
                Assert.Equal((512L, "SetEnemyStartLocPrio"), (call.Step, call.Native));
                Assert.Equal([1, 2, 3], call.Arguments.Take(3));
                Assert.IsType<int>(call.Arguments[3]);
            });
        Assert.Empty(simulation.Log);
    }

    [Fact]
    public void A_handle_argument_is_its_id_as_lua_reads_it()
    {
        using var simulation = Load("""
            SetMapName(GetHandleId(MAP_LOC_PRIO_HIGH))
            SetEnemyStartLocPrio(1, 2, 3, MAP_LOC_PRIO_HIGH)
            """);

        var id = int.Parse((string)simulation.RecordedCalls[0].Arguments[0]!, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(id, simulation.RecordedCalls[1].Arguments[3]);
    }
}
