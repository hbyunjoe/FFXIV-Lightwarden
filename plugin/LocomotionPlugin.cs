using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using CharacterStruct = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using CharacterModes = FFXIVClientStructs.FFXIV.Client.Game.Character.CharacterModes;

namespace Lightwarden;

public sealed partial class Plugin
{
    private bool motionConfigured;
    private bool motionUnavailable;
    private readonly StepSplash shufflePlayer = new();
    private readonly ShuffleWatch shuffleWatch = new();

    private void UpdateLocomotion(bool feetOn, bool aloft)
    {
        if (config.Locomotion is not { Enabled: true } s)
        {
            if (motionConfigured) feet.ConfigureMotion(0, 0, default, "Off");
            shuffleWatch.Reset();
            motionConfigured = false;
            return;
        }
        motionConfigured = true;
        if (motionUnavailable) return;
        try { ConfigureLocomotion(feetOn, aloft, s); }
        catch (Exception ex)
        {
            motionUnavailable = true;
            shuffleWatch.Reset();
            feet.ConfigureMotion(0, 0, default, "Movement paused for this session");
            Log.Error(ex, "Lightwarden: local motion could not read player state. Movement paused for this session.");
        }
    }

    private void ConfigureLocomotion(bool feetOn, bool aloft, LocomotionSettings s)
    {
        if (!feetOn || !config.FootIkWalk || Client.IsGPosing ||
            Conditions[ConditionFlag.BetweenAreas] || Conditions[ConditionFlag.BetweenAreas51] ||
            Conditions[ConditionFlag.WatchingCutscene] || Conditions[ConditionFlag.WatchingCutscene78] ||
            Conditions[ConditionFlag.OccupiedInCutSceneEvent])
        {
            feet.ConfigureMotion(0, 0, default, "Waiting for gameplay and walking Foot IK");
            shuffleWatch.Reset();
            return;
        }

        const StatusFlags blocked = StatusFlags.WeaponOut | StatusFlags.OffhandOut | StatusFlags.IsCasting | StatusFlags.InCombat;
        if (aloft || Conditions[ConditionFlag.Mounted] || Conditions[ConditionFlag.RidingPillion] ||
            Conditions[ConditionFlag.InCombat] || Conditions[ConditionFlag.Casting] ||
            Objects.LocalPlayer is not { } me || me.IsDead || (me.StatusFlags & blocked) != 0)
        {
            feet.ConfigureMotion(0, 0, default, "Paused. Walk on foot with your weapon sheathed and out of combat.");
            shuffleWatch.Reset();
            return;
        }
        var settings = s.Read();
        feet.ConfigureMotion(me.Address, (uint)Client.TerritoryType, settings, "");
        if (settings.Sound && !shufflePlayer.Broken)
            PlayShuffleStep(me.Address, me.EntityId, me.Position, s);
        else shuffleWatch.Reset();
    }

    private unsafe void PlayShuffleStep(nint address, uint entity, System.Numerics.Vector3 root, LocomotionSettings s)
    {
        try
        {
            bool contact = feet.TakeShuffleStep(entity, out var step);
            bool auto = s.MatchShuffleSound && SoundReadAllowed && !shuffleWatch.Failed;
            if (!auto) shuffleWatch.Reset();
            if (address == 0 || (!auto && !contact)) return;
            var actor = (CharacterStruct*)address;
            var window = feet.ShuffleWindow(entity);
            if ((!window.Moving && !window.Braking) || actor->Mode != CharacterModes.Normal || actor->IsJumping())
            {
                shuffleWatch.Reset();
                return;
            }
            var looks = actor->DrawData.CustomizeData;
            var now = System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;
            StepBank? matched = null;
            if (auto)
            {
                try { matched = shuffleWatch.Update(window, root, looks.Race, looks.Sex, now, contact, stepSplash, shufflePlayer); }
                catch (Exception ex)
                {
                    shuffleWatch.Disable();
                    Log.Error(ex, "Lightwarden: could not match a footstep. Using the shuffle fallback.");
                }
            }
            if (!contact) return;
            var bank = matched ?? new StepBank(s.ShuffleSurface, s.ShuffleBoots, wetWeather is 7 or 8 or 10);
            shufflePlayer.ShuffleDry = ShuffleSounds.Path(bank.Surface, bank.Boots, looks.Race, looks.Sex, false);
            shufflePlayer.ShuffleWet = ShuffleSounds.Path(bank.Surface, bank.Boots, looks.Race, looks.Sex, true);
            var at = step.Position;
            shufflePlayer.Play(at.X, at.Y, at.Z, step.Catch, looks.Race, looks.Sex, bank.Wet,
                Math.Clamp(s.ShuffleVolume, 0f, 1f) * step.Gain, now, Data);
        }
        catch (Exception ex)
        {
            shufflePlayer.Fail(ex);
            Log.Error(ex, "Lightwarden: shuffle audio paused for the session.");
        }
    }

    private static bool DrawLocomotion(Plugin p, Configuration c)
    {
        var s = c.Locomotion ??= new();
        Ui.Heading("Movement");
        var changed = Ui.Checkbox("Weight and momentum##lwMoveEnabled", ref s.Enabled);
        if (ImGui.IsItemHovered()) Ui.Tip("Your own character on foot, out of combat with weapons sheathed. Uses the current walk and run animations. Leaves the controls, camera and movement speed alone.");
        if (!s.Enabled && !Ui.Indexing) return changed;
        string? warning = !c.FootIk || !c.FootIkWalk ? "Enable Foot IK and Walking too above." :
            p.motionUnavailable ? "Movement paused for this session. See the plugin log." :
            p.feet.Failed ? "Foot IK is unavailable." : null;
        if (warning != null) Ui.Warn(warning);

        if (Ui.TreeNode("Walking and balance##lwMoveGroupWalking"))
        {
            changed |= Ui.Checkbox("Firmer foot planting##lwMoveRefinePlant", ref s.RefinePlant);
            if (ImGui.IsItemHovered()) Ui.Tip("Catch the foot earlier and hold it a little longer during a stride. Use Foot hold to adjust the strength.");
            changed |= Ui.SliderFloat("Foot hold##lwMoveHold", ref s.Hold, 0, 1, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Reduces sliding during the planted part of a stride. Lower this first if feet catch during turns.");
            changed |= Ui.Checkbox("Roll from heel to toe##lwMoveRollSteps", ref s.RollSteps);
            if (ImGui.IsItemHovered()) Ui.Tip("On level ground, raise the toe at contact, then lift the heel as the foot passes behind you. Lower this for unusual shoes.");
            if (s.RollSteps || Ui.Indexing)
                changed |= Ui.SliderFloat("Foot roll##lwMoveRollSize", ref s.RollSize, 0, 1.4f, "%.2f x");
            changed |= Ui.Checkbox("Turn hips and shoulders with each stride##lwMoveCounterTurn", ref s.CounterTurn);
            if (ImGui.IsItemHovered()) Ui.Tip("Turn the pelvis with the leading leg and the shoulders the other way. Follows your actual stride.");
            if (s.CounterTurn || Ui.Indexing)
                changed |= Ui.SliderFloat("Counter-rotation##lwMoveCounterSize", ref s.CounterSize, 0, 1.4f, "%.2f x");
            changed |= Ui.Checkbox("Shift weight while standing##lwMoveIdleBalance", ref s.IdleBalance);
            if (ImGui.IsItemHovered()) Ui.Tip("Settle onto the straighter leg or lower foot on uneven ground. A balanced stance stays still.");
            if (s.IdleBalance || Ui.Indexing)
                changed |= Ui.SliderFloat("Idle shift##lwMoveIdleSize", ref s.IdleSize, 0, 1.4f, "%.2f x");
            changed |= Ui.SliderFloat("Weight shift##lwMoveTransfer", ref s.Transfer, 0, .04f, "%.3f");
            if (ImGui.IsItemHovered()) Ui.Tip("Share of your leg length to shift towards the supporting foot. 0.02 means 2%.");
            changed |= Ui.Checkbox("Blend walk, run and stop##lwMoveBlendGaits", ref s.BlendGaits);
            if (ImGui.IsItemHovered()) Ui.Tip("Ease abrupt changes at the hips, spine and upper arms when starting, changing pace, stopping or reversing. Regular strides keep their timing.");
            if (s.BlendGaits || Ui.Indexing)
                changed |= Ui.SliderFloat("Blend time##lwMoveBlendSeconds", ref s.BlendSeconds, .08f, .28f, "%.2f s");
            changed |= Ui.SliderFloat("Momentum half-life##lwMoveHalfLife", ref s.HalfLife, .04f, .30f, "%.3f s");
            Ui.TreePop();
        }
        if (Ui.TreeNode("Turning##lwMoveGroupTurning"))
        {
            changed |= Ui.SliderFloat("Turn lean##lwMoveTurn", ref s.Turn, 0, 24, "%.1f deg");
            changed |= Ui.Checkbox("Plant a foot on sharp turns##lwMovePlantTurns", ref s.PlantTurns);
            if (ImGui.IsItemHovered()) Ui.Tip("Run straight, then take a tight corner without stopping. Movement details shows the last pivot and foot correction.");
            if (s.PlantTurns || Ui.Indexing)
                changed |= Ui.SliderFloat("Pivot strength##lwMovePivotSize", ref s.PivotSize, 0, 1.4f, "%.2f x");
            changed |= Ui.Checkbox("Step while turning in place##lwMoveTurnInPlace", ref s.TurnInPlace);
            if (ImGui.IsItemHovered()) Ui.Tip("Stand on level ground and turn your character. The feet step in sequence as the hips catch up. Rotating only the camera has no effect.");
            if (s.TurnInPlace || Ui.Indexing)
                changed |= Ui.SliderFloat("Turn step size##lwMoveTurnStepSize", ref s.TurnStepSize, 0, 1.4f, "%.2f x");
            changed |= Ui.Checkbox("Steady head and lead into turns##lwMoveSteadyHead", ref s.SteadyHead);
            if (ImGui.IsItemHovered()) Ui.Tip("Soften the extra lean at the neck and turn the head a little sooner than the shoulders. Leaves the camera alone.");
            if (s.SteadyHead || Ui.Indexing)
                changed |= Ui.SliderFloat("Head response##lwMoveHeadSize", ref s.HeadSize, 0, 1.4f, "%.2f x");
            changed |= Ui.SliderFloat("Hip lag##lwMoveHipLag", ref s.HipLag, 0, 20, "%.1f deg");
            changed |= Ui.SliderFloat("Shoulder turn##lwMoveShoulders", ref s.Shoulders, 0, 16, "%.1f deg");
            Ui.TreePop();
        }
        if (Ui.TreeNode("Starts and stops##lwMoveGroupStartsStops"))
        {
            changed |= Ui.SliderFloat("Starting lean##lwMoveStart", ref s.Start, 0, 16, "%.1f deg");
            changed |= Ui.Checkbox("Push off into a run##lwMovePushOff", ref s.PushOff);
            if (ImGui.IsItemHovered()) Ui.Tip("From a standstill on level ground, load one leg, lift its heel and drive into the first stride. The game controls your speed.");
            if (s.PushOff || Ui.Indexing)
                changed |= Ui.SliderFloat("Push-off strength##lwMovePushSize", ref s.PushSize, 0, 2, "%.2f x");
            changed |= Ui.SliderFloat("Braking lean##lwMoveStop", ref s.Stop, 0, 18, "%.1f deg");
            changed |= Ui.Checkbox("Weighted stops##lwMoveWeightedStops", ref s.WeightedStops);
            if (ImGui.IsItemHovered()) Ui.Tip("After a run, the hips sit back and the knees soften before the chest settles. Turn this off for the original lean. Compare from the side after a straight run.");
            if (s.WeightedStops || Ui.Indexing)
            {
                changed |= Ui.SliderFloat("Stop duration##lwMoveStopTime", ref s.StopTime, .30f, .75f, "%.2f s");
                changed |= Ui.SliderFloat("Stop dip##lwMoveStopDip", ref s.StopDip, 0, .095f, "%.3f");
                if (ImGui.IsItemHovered()) Ui.Tip("Maximum fraction of your leg length absorbed by the knees. 0.06 means 6%. Short steps and slow walks use less.");
                changed |= Ui.Checkbox("Brake with a shuffle##lwMoveShuffle", ref s.Shuffle);
                if (ImGui.IsItemHovered()) Ui.Tip("On fairly level ground, step forward to catch a run, bring the other foot up and settle into idle. Turn off to compare with the original weighted stop.");
                if (s.Shuffle || Ui.Indexing)
                {
                    changed |= Ui.Checkbox("Smooth shuffle and quick restarts##lwMoveSmoothShuffle", ref s.SmoothShuffle);
                    if (ImGui.IsItemHovered()) Ui.Tip("Ease into the catching step. Start running again during the stop to blend straight back into your stride.");
                    changed |= Ui.SliderFloat("Shuffle size##lwMoveShuffleSize", ref s.ShuffleSize, 0, 1.4f, "%.2f x");
                }
            }
            Ui.TreePop();
        }
        if (Ui.TreeNode("Stairs, slopes and landings##lwMoveGroupTerrain"))
        {
            changed |= Ui.Checkbox("Lift knees on stairs##lwMoveStairSteps", ref s.StairSteps);
            if (ImGui.IsItemHovered()) Ui.Tip("Clear the next tread while shifting weight toward the supporting leg. Uses the steps Foot IK can see. A smooth ramp retains the slope treatment.");
            if (s.StairSteps || Ui.Indexing)
                changed |= Ui.SliderFloat("Stair movement##lwMoveStairSize", ref s.StairSize, 0, 1.4f, "%.2f x");
            changed |= Ui.SliderFloat("Slope lean##lwMoveGrade", ref s.Grade, 0, 10, "%.1f deg");
            changed |= Ui.Checkbox("Adjust strides on slopes##lwMoveTerrainSteps", ref s.TerrainSteps);
            if (ImGui.IsItemHovered()) Ui.Tip("Lift the swinging foot uphill. Shorten the stride and soften the knees downhill. Foot IK still handles the ground.");
            if (s.TerrainSteps || Ui.Indexing)
                changed |= Ui.SliderFloat("Slope stride strength##lwMoveTerrainWeight", ref s.TerrainWeight, 0, 1.4f, "%.2f x");
            changed |= Ui.Checkbox("Heavier landings##lwMoveHeavyLandings", ref s.HeavyLandings);
            if (ImGui.IsItemHovered()) Ui.Tip("After a jump, flex the knees, sit back and let the chest follow. Longer drops take longer to recover. Uses Landing dip below.");
            if (s.HeavyLandings || Ui.Indexing)
                changed |= Ui.SliderFloat("Landing weight##lwMoveLandingWeight", ref s.LandingWeight, 0, 1.4f, "%.2f x");
            changed |= Ui.SliderFloat("Landing dip##lwMoveLanding", ref s.Landing, 0, .12f, "%.3f");
            if (ImGui.IsItemHovered()) Ui.Tip("Maximum share of your leg length absorbed by the knees after a jump. 0.08 means 8%.");
            Ui.TreePop();
        }
        if (Ui.TreeNode("Footstep sounds##lwMoveGroupStepsAudio"))
        {
            if ((!s.WeightedStops || !s.Shuffle) && !Ui.Indexing)
            {
                ImGui.TextDisabled("Enable Weighted stops and Brake with a shuffle under Starts and stops.");
            }
            else
            {
                changed |= Ui.Checkbox("Shuffle footsteps##lwMoveShuffleSound", ref s.ShuffleSound);
                if (ImGui.IsItemHovered()) Ui.Tip("Add a firm footfall and a softer follow-up at your feet as you brake. Uses the game's own step sounds and volume settings.");
                if (s.ShuffleSound || Ui.Indexing)
                {
                    changed |= Ui.SliderFloat("Shuffle volume##lwMoveShuffleVolume", ref s.ShuffleVolume, 0, 1, "%.2f");
                    changed |= Ui.Checkbox("Match my last footstep##lwMoveMatchShuffleSound", ref s.MatchShuffleSound);
                    if (ImGui.IsItemHovered()) Ui.Tip("Use the surface, footwear and wet or dry sound of your last nearby game step for both feet. If no recent step matches, use the choices below.");
                    int surface = ShuffleSounds.ValidIndex(s.ShuffleSurface);
                    if (Ui.Combo(s.MatchShuffleSound ? "Fallback surface##lwMoveShuffleSurface" : "Shuffle surface##lwMoveShuffleSurface", ref surface, ShuffleSounds.Choices))
                    {
                        s.ShuffleSurface = surface;
                        changed = true;
                    }
                    if (ImGui.IsItemHovered()) Ui.Tip("Choose a fallback for unrecognized footsteps. Wet and dry sounds follow the weather.");
                    changed |= Ui.Checkbox(s.MatchShuffleSound ? "Boots for fallback##lwMoveShuffleBoots" : "Boots for shuffle##lwMoveShuffleBoots", ref s.ShuffleBoots);
                    ImGui.PushTextWrapPos(0f);
                    if (s.MatchShuffleSound) ImGui.TextDisabled(p.SoundReadAllowed ? p.shuffleWatch.Status : "Match unavailable on this build. Using manual settings.");
                    if (p.shufflePlayer.ShuffleDry != null || p.shufflePlayer.Broken) ImGui.TextDisabled(p.shufflePlayer.Status);
                    ImGui.PopTextWrapPos();
                }
            }
            Ui.TreePop();
        }
        if (Ui.TreeNode("Movement details##lwMoveDetails"))
        {
            if (warning == null)
            {
                ImGui.PushTextWrapPos(0f);
                ImGui.TextDisabled(p.feet.MotionReport());
                ImGui.PopTextWrapPos();
            }
            else ImGui.TextDisabled("Movement is paused.");
            Ui.TreePop();
        }
        if (ImGui.SmallButton("Reset movement##lwMoveReset"))
        {
            c.Locomotion = new();
            changed = true;
        }
        if (ImGui.IsItemHovered()) Ui.Tip("Restore the default movement and shuffle sound settings. Leaves Foot IK and graphics alone.");
        return changed;
    }
}
