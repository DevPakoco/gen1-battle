// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Data;
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Moves that protect, hinder or do nothing.</summary>
public class SupportMoveTests
{
    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: FocusEnergy effect")]
    [Source("core.asm:CriticalHitTest")]
    public void FocusEnergy_effect()
    {
        // While the user remains active, its chance for a critical hit is quartered. Fails if the user
        // already has the effect. If any Pokemon uses Haze, this effect ends.
        const byte crit = 2;
        var t = new BattleTest(
            [crit, MinDamage, Hit, crit, MinDamage, Hit],
            [new("Gripper", "Steady Breath", "Heave")],
            [new("Smogball", "Blur Step", "Fog")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Steady Breath"), P1(1)));
        log.Add(new StartEvent(P1(1), StartReason.FocusEnergy));
        log.Add(new MoveEvent(P2(1), Move("Blur Step"), P2(1)));
        log.Add(new BoostEvent(P2(1), BoostReason.Evasion, 1));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(new MoveEvent(P1(1), Move("Heave"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 60;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Fog"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Haze));
        log.Add(new ClearAllBoostEvent());
        log.Add(new EndEvent(P1(1), EndReason.FocusEnergySilent));
        log.Add(new TurnEvent(3));
        // No crit after Focus Energy (https://pkmn.cc/bulba-glitch-1#Critical_hit_ratio_error)
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        log.Add(new MoveEvent(P1(1), Move("Heave"), P2(1)));
        log.Add(new CritEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 115;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Blur Step"), P2(1)));
        log.Add(new BoostEvent(P2(1), BoostReason.Evasion, 1));
        log.Add(new TurnEvent(4));
        // Crit once Haze removes Focus Energy
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Mist effect")]
    public void Mist_effect()
    {
        // While the user remains active, it is protected from having its stat stages lowered by other
        // Pokemon, unless caused by the secondary effect of a move. Fails if the user already has the
        // effect. If any Pokemon uses Haze, this effect ends.
        const byte PROC = 84;
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, PROC, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, Hit],
            [new("Frostwing", "Damp Veil", "Beak Jab")],
            [new("Furwave", "Glow Ray", "Snarl", "Fog")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Damp Veil"), P1(1)));
        log.Add(new StartEvent(P1(1), StartReason.Mist));
        log.Add(new MoveEvent(P2(1), Move("Glow Ray"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 42;
        log.Add(t.Damaged(P1(1)));
        log.Add(new BoostEvent(P1(1), BoostReason.Attack, -1));
        log.Add(new TurnEvent(2));
        // Mist doesn't protect against secondary effects
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.True(t.Active(Player.P1).Volatiles.Mist);
        Assert.Equal(-1, t.Active(Player.P1).Boosts.Attack);
        log.Add(new MoveEvent(P1(1), Move("Beak Jab"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 31;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Snarl"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Mist));
        log.Add(new FailEvent(P1(1), FailReason.None));
        log.Add(new TurnEvent(3));
        // Mist does protect against primary stat lowering effects
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        Assert.Equal(-1, t.Active(Player.P1).Boosts.Attack);
        log.Add(new MoveEvent(P1(1), Move("Beak Jab"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 31;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Fog"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Haze));
        log.Add(new ClearAllBoostEvent());
        log.Add(new EndEvent(P1(1), EndReason.MistSilent));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(3)));
        log.Add(new MoveEvent(P1(1), Move("Beak Jab"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 48;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Snarl"), P1(1)));
        log.Add(new BoostEvent(P1(1), BoostReason.Attack, -1));
        log.Add(new TurnEvent(5));
        // Haze ends Mist's effect
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        Assert.False(t.Active(Player.P1).Volatiles.Mist);
        Assert.Equal(-1, t.Active(Player.P1).Boosts.Attack);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Splash effect")]
    [Source("effects.asm:SplashEffect")]
    public void Splash_effect()
    {
        var t = new BattleTest([new("Ragewyrm", "Flop")], [new("Flopfish", "Flop")]);
        t.ExpectedLog.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        t.ExpectedLog.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        t.ExpectedLog.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        t.ExpectedLog.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: SwitchAndTeleport effect")]
    [Source("effects.asm:SwitchAndTeleportEffect")]
    public void SwitchAndTeleport_effect()
    {
        var t = new BattleTest([new("Psyling", "Blink")], [new("Finchlet", "Gale")]);
        var log = t.ExpectedLog;

        // Both fail in a link battle, with no roll.
        for (ushort turn = 2; turn <= 3; turn++)
        {
            log.Add(new MoveEvent(P1(1), Move("Blink"), P1(1)));
            log.Add(new FailEvent(P1(1), FailReason.None));
            log.Add(new LastStillEvent());
            log.Add(new MoveEvent(P2(1), Move("Gale"), P1(1)));
            log.Add(new FailEvent(P2(1), FailReason.None));
            log.Add(new LastStillEvent());
            log.Add(new TurnEvent(turn));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        }

        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Disable effect")]
    public void Disable_effect()
    {
        // For 0 to 7 turns, one of the target's known moves that has at least 1 PP remaining becomes
        // disabled, at random. Fails if one of the target's moves is already disabled, or if none of
        // the target's moves have PP remaining. If any Pokemon uses Haze, this effect ends. Whether or
        // not this move was successful, it counts as a hit for the purposes of the opponent's use of
        // Rage.
        const byte NO_FRZ = 26;
        const byte DISABLE_DURATION_1 = 0;
        const byte DISABLE_DURATION_5 = 4;
        const byte DISABLE_MOVE_1 = 0;
        // Note move "2: here is actually the 3rd slot (Rest) because slot 2 gets set to 0 PP
        const byte DISABLE_MOVE_2 = 2;
        const byte DISABLE_MOVE_4 = 3;
        var t = new BattleTest(
            [Hit, DISABLE_MOVE_1, DISABLE_DURATION_1, NoCrit, MinDamage, Hit, Hit, DISABLE_MOVE_2, DISABLE_DURATION_5, NoCrit, MinDamage, Hit, Hit, DISABLE_MOVE_4, DISABLE_DURATION_5, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NO_FRZ],
            [new("Brainduck", "Lockdown", "Water Shot")],
            [new("Furwave", "Water Shot", "Fog", "Nap", "Snowstorm"), new("Furblaze", "Flame Jet")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Lockdown"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Disable, Move("Water Shot")));
        log.Add(new EndEvent(P2(1), EndReason.Disable));
        log.Add(new MoveEvent(P2(1), Move("Water Shot"), P1(1)));
        log.Add(new ResistedEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 27;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(2));
        // Disable can end immediately
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        // (140/256) * (255/256) * (1/4) * (1/8) * (224/256) * (1/39)
        Assert.Equal(0, t.Active(Player.P2).Volatiles.DisabledSlot);
        Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2), Choice.Move(3), Choice.Move(4)], t.Choices(Player.P2));
        log.Add(new MoveEvent(P1(1), Move("Lockdown"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Disable, Move("Nap")));
        log.Add(new MoveEvent(P2(1), Move("Water Shot"), P1(1)));
        log.Add(new ResistedEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 27;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(3));
        // Should skip over moves which are already out of PP
        t.Active(Player.P2).Moves[1].PP = 0;
        t.ActualCreature(P2(1)).Moves[1].PP = 0;
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        //  (140/256) * (255/256) * (1/3) * (7/8) * (224/256) * (1/39)
        Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(4)], t.Choices(Player.P2));
        t.Active(Player.P2).Volatiles.DisableTurns = 0;
        t.Active(Player.P2).Volatiles.DisabledSlot = 0;
        t.Active(Player.P2).Moves[1].PP = 1;
        t.ActualCreature(P2(1)).Moves[1].PP = 1;
        log.Add(new MoveEvent(P1(1), Move("Lockdown"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Disable, Move("Snowstorm")));
        log.Add(new CantEvent(P2(1), CantReason.Disable, Move("Snowstorm")));
        log.Add(new TurnEvent(4));
        // Can be disabled for many turns
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(4)));
        Assert.Equal(4, t.Active(Player.P2).Volatiles.DisableTurns);
        Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2), Choice.Move(3)], t.Choices(Player.P2));
        log.Add(new MoveEvent(P1(1), Move("Lockdown"), P2(1)));
        log.Add(new FailEvent(P2(1), FailReason.None));
        log.Add(new MoveEvent(P2(1), Move("Water Shot"), P1(1)));
        log.Add(new ResistedEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 27;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(5));
        // Disable fails if a move is already disabled
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        // (140/256) * (255/256) * (6/7) * (224/256) * (1/39)
        Assert.Equal(3, t.Active(Player.P2).Volatiles.DisableTurns);
        Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2), Choice.Move(3)], t.Choices(Player.P2));
        log.Add(new MoveEvent(P1(1), Move("Water Shot"), P2(1)));
        log.Add(new ResistedEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 17;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Fog"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Haze));
        log.Add(new ClearAllBoostEvent());
        log.Add(new EndEvent(P2(1), EndReason.DisableSilent));
        log.Add(new TurnEvent(6));
        // Haze clears disable
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        Assert.Equal(0, t.Active(Player.P2).Volatiles.DisabledSlot);
        Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(3), Choice.Move(4)], t.Choices(Player.P2));
        log.Add(new MoveEvent(P1(1), Move("Water Shot"), P2(1)));
        log.Add(new ResistedEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 17;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Snowstorm"), P1(1)));
        log.Add(new ResistedEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 53;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(7));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(4)));
        // (255/256) *(229/256) * (214/256) * (224/256) * (1/39) ** 2 * (230/256)
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: LightScreen effect")]
    public void LightScreen_effect()
    {
        // While the user remains active, its Special is doubled when taking damage. Critical hits
        // ignore this effect. If any Pokemon uses Haze, this effect ends.
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, Crit, MinDamage, Hit],
            [new("Puffnurse", "Glow Wall", "Flop")],
            [new("Furwave", "Water Shot", "Fog")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P2(1), Move("Water Shot"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 45;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Glow Wall"), P1(1)));
        log.Add(new StartEvent(P1(1), StartReason.LightScreen));
        log.Add(new TurnEvent(2));
        // Water Gun does normal damage before Light Screen
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.True(t.Active(Player.P1).Volatiles.LightScreen);
        log.Add(new MoveEvent(P2(1), Move("Water Shot"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 23;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new TurnEvent(3));
        // Water Gun's damage is reduced after Light Screen
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        log.Add(new MoveEvent(P2(1), Move("Water Shot"), P1(1)));
        log.Add(new CritEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 87;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new TurnEvent(4));
        // Critical hits ignore Light Screen
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        log.Add(new MoveEvent(P2(1), Move("Fog"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Haze));
        log.Add(new ClearAllBoostEvent());
        log.Add(new EndEvent(P1(1), EndReason.LightScreenSilent));
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new TurnEvent(5));
        // Haze removes Light Screen
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        Assert.False(t.Active(Player.P1).Volatiles.LightScreen);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Reflect effect")]
    public void Reflect_effect()
    {
        // While the user remains active, its Defense is doubled when taking damage. Critical hits
        // ignore this protection. This effect can be removed by Haze.
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, Crit, MinDamage, Hit],
            [new("Puffnurse", "Mirror Wall", "Flop")],
            [new("Furwave", "Bump", "Fog")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P2(1), Move("Bump"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 54;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Mirror Wall"), P1(1)));
        log.Add(new StartEvent(P1(1), StartReason.Reflect));
        log.Add(new TurnEvent(2));
        // Tackle does normal damage before Reflect
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.True(t.Active(Player.P1).Volatiles.Reflect);
        log.Add(new MoveEvent(P2(1), Move("Bump"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 28;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new TurnEvent(3));
        // Tackle's damage is reduced after Reflect
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        log.Add(new MoveEvent(P2(1), Move("Bump"), P1(1)));
        log.Add(new CritEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 104;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new TurnEvent(4));
        // Critical hits ignore Reflect
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        log.Add(new MoveEvent(P2(1), Move("Fog"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Haze));
        log.Add(new ClearAllBoostEvent());
        log.Add(new EndEvent(P1(1), EndReason.ReflectSilent));
        log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
        log.Add(new TurnEvent(5));
        // Haze removes Reflect
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        Assert.False(t.Active(Player.P1).Volatiles.Reflect);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Haze effect")]
    public void Haze_effect()
    {
        // Resets the stat stages of both Pokemon to 0 and removes stat reductions due to burn and
        // paralysis. Resets Toxic counters to 0 and removes the effect of confusion, Disable, Focus
        // Energy, Leech Seed, Light Screen, Mist, and Reflect from both Pokemon. Removes the opponent's
        // non-volatile status condition.
        const byte PAR_CAN = 255;
        const byte PROC = 0;
        const byte CFZ_5 = 3;
        const byte CFZ_CAN = 0;
        byte haze = Move("Fog");
        byte ember = Move("Cinder");
        var t = new BattleTest(
            [Hit, Hit, Hit, PAR_CAN, Hit, CFZ_5, CFZ_CAN, PAR_CAN, haze, PAR_CAN, ember, NoCrit, MinDamage, Hit, PROC, PAR_CAN],
            [new("Fangbat", "Bad Venom", "Quickstep", "Dizzy Light", "Wag Finger")],
            [new("Palmhead", "Parasite Seed", "Numb Dust", "Blur Step", "Flop")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Bad Venom"), P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Poison;
        log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
        log.Add(new MoveEvent(P2(1), Move("Parasite Seed"), P1(1)));
        log.Add(new StartEvent(P1(1), StartReason.LeechSeed));
        t.ExpectedCreature(P2(1)).Hp -= 24;
        log.Add(t.Damaged(P2(1), DamageReason.Poison));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(278, t.Active(Player.P1).Stats.Speed);
        Assert.Equal(1, t.Active(Player.P2).Volatiles.ToxicCounter);
        log.Add(new MoveEvent(P1(1), Move("Quickstep"), P1(1)));
        log.Add(new BoostEvent(P1(1), BoostReason.Speed, 2));
        t.ExpectedCreature(P1(1)).Hp -= 22;
        log.Add(t.Damaged(P1(1), DamageReason.LeechSeed));
        t.ExpectedCreature(P2(1)).Hp += 22;
        log.Add(t.Healed(P2(1), HealReason.Silent));
        log.Add(new MoveEvent(P2(1), Move("Numb Dust"), P1(1)));
        t.ExpectedCreature(P1(1)).Status = Status.Paralysis;
        log.Add(new StatusEvent(P1(1), t.ExpectedCreature(P1(1)).Status, StatusReason.None));
        t.ExpectedCreature(P2(1)).Hp -= 48;
        log.Add(t.Damaged(P2(1), DamageReason.Poison));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        Assert.Equal(2, t.Active(Player.P1).Boosts.Speed);
        Assert.Equal(139, t.Active(Player.P1).Stats.Speed);
        Assert.Equal(2, t.Active(Player.P2).Volatiles.ToxicCounter);
        log.Add(new MoveEvent(P2(1), Move("Blur Step"), P2(1)));
        log.Add(new BoostEvent(P2(1), BoostReason.Evasion, 1));
        t.ExpectedCreature(P2(1)).Hp -= 72;
        log.Add(t.Damaged(P2(1), DamageReason.Poison));
        log.Add(new MoveEvent(P1(1), Move("Dizzy Light"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Confusion));
        t.ExpectedCreature(P1(1)).Hp -= 22;
        log.Add(t.Damaged(P1(1), DamageReason.LeechSeed));
        t.ExpectedCreature(P2(1)).Hp += 22;
        log.Add(t.Healed(P2(1), HealReason.Silent));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(3), Choice.Move(3)));
        Assert.Equal(1, t.Active(Player.P2).Boosts.Evasion);
        Assert.True(t.Active(Player.P2).Volatiles.Confusion);
        Assert.Equal(3, t.Active(Player.P2).Volatiles.ToxicCounter);
        log.Add(new ActivateEvent(P2(1), ActivateReason.Confusion));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        t.ExpectedCreature(P2(1)).Hp -= 96;
        log.Add(t.Damaged(P2(1), DamageReason.Poison));
        log.Add(new MoveEvent(P1(1), Move("Wag Finger"), P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Fog"), P1(1), Move("Wag Finger")));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Haze));
        log.Add(new ClearAllBoostEvent());
        log.Add(new CureStatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, CureStatusReason.Silent));
        log.Add(new EndEvent(P1(1), EndReason.LeechSeedSilent));
        t.ExpectedCreature(P2(1)).Status = 0;
        log.Add(new EndEvent(P2(1), EndReason.ConfusionSilent));
        log.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(4), Choice.Move(4)));
        Assert.False(t.Active(Player.P1).Volatiles.LeechSeed);
        Assert.Equal(0, t.Active(Player.P1).Boosts.Speed);
        Assert.Equal(278, t.Active(Player.P1).Stats.Speed);
        Assert.Equal(4, t.Active(Player.P2).Volatiles.ToxicCounter);
        Assert.False(t.Active(Player.P2).Volatiles.Confusion);
        Assert.Equal(0, t.Active(Player.P2).Boosts.Evasion);
        log.Add(new MoveEvent(P1(1), Move("Wag Finger"), P1(1)));
        log.Add(new MoveEvent(P1(1), Move("Cinder"), P2(1), Move("Wag Finger")));
        log.Add(new SuperEffectiveEvent(P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 42;
        log.Add(t.Damaged(P2(1)));
        t.ExpectedCreature(P2(1)).Status = Status.Burn;
        log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        t.ExpectedCreature(P2(1)).Hp -= 24;
        log.Add(t.Damaged(P2(1), DamageReason.Burn));
        log.Add(new TurnEvent(6));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(4), Choice.Move(4)));
        // (3/4) * (1/163) * (255/256) * (211/256) * (1/39) * (26/256)
        Assert.Equal(4, t.Active(Player.P2).Volatiles.ToxicCounter);
        log.Add(new MoveEvent(P1(1), Move("Quickstep"), P1(1)));
        log.Add(new BoostEvent(P1(1), BoostReason.Speed, 2));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        t.ExpectedCreature(P2(1)).Hp -= 24;
        log.Add(t.Damaged(P2(1), DamageReason.Burn));
        log.Add(new TurnEvent(7));
        BattleResult result = BattleResult.Default;
        Assert.Equal(result, t.Update(Choice.Move(2), Choice.Move(4)));
        Assert.Equal(2, t.Active(Player.P1).Boosts.Speed);
        Assert.Equal(556, t.Active(Player.P1).Stats.Speed);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Conversion effect")]
    public void Conversion_effect()
    {
        // Causes the user's types to become the same as the current types of the target.
        var t = new BattleTest(
            [],
            [new("Polypixel", "Recolor")],
            [new("Drowsyshell", "Flop")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Recolor"), P2(1)));
        log.Add(new StartEvent(P1(1), StartReason.TypeChange, (byte)CreatureType.Water, (byte)CreatureType.Psychic, P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Substitute effect")]
    public void Substitute_effect()
    {
        // The user takes 1/4 of its maximum HP, rounded down, and puts it into a substitute to take its
        // place in battle. The substitute has 1 HP plus the HP used to create it, and is removed once
        // enough damage is inflicted on it or 255 damage is inflicted at once, or if the user switches
        // out or faints. Until the substitute is broken, it receives damage from all attacks made by
        // the opposing Pokemon and shields the user from status effects and stat stage changes caused
        // by the opponent, unless the effect is Disable, Leech Seed, sleep, primary paralysis, or
        // secondary confusion and the user's substitute did not break. The user still takes normal
        // damage from status effects while behind its substitute, unless the effect is confusion
        // damage, which is applied to the opposing Pokemon's substitute instead. If the substitute
        // breaks during a multi-hit attack, the attack ends. Fails if the user does not have enough HP
        // remaining to create a substitute, or if it already has a substitute. The user will create a
        // substitute and then faint if its current HP is exactly 1/4 of its maximum HP.
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, Hit, Hit],
            [new("Cloneking", "Decoy", "Flop"), new("Psyling", "Decoy") { Level = 2, Hp = 3, StatExp = default }],
            [new("Shockbrute", "Blinding Light", "Heave") { StatExp = default }]);
        var log = t.ExpectedLog;
        t.ExpectedCreature(P1(2)).Stats = t.ExpectedCreature(P1(2)).Stats with { Hp = 3 };
        t.ActualCreature(P1(2)).Stats = t.ActualCreature(P1(2)).Stats with { Hp = 3 };
        log.Add(new MoveEvent(P1(1), Move("Decoy"), P1(1)));
        log.Add(new StartEvent(P1(1), StartReason.Substitute));
        t.ExpectedCreature(P1(1)).Hp -= 103;
        log.Add(t.Damaged(P1(1)));
        log.Add(new MoveEvent(P2(1), Move("Blinding Light"), P1(1)));
        log.Add(new FailEvent(P1(1), FailReason.None));
        log.Add(new TurnEvent(2));
        // Takes 1/4 of maximum HP to make a Substitute with that HP + 1, protects against stat down
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(104, t.Active(Player.P1).Volatiles.SubstituteHp);
        log.Add(new MoveEvent(P1(1), Move("Decoy"), P1(1)));
        log.Add(new FailEvent(P1(1), FailReason.Substitute));
        log.Add(new MoveEvent(P2(1), Move("Heave"), P1(1)));
        log.Add(new ActivateEvent(P1(1), ActivateReason.Substitute));
        log.Add(new TurnEvent(3));
        // Can't make a Substitute if you already have one, absorbs damage
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
        Assert.Equal(62, t.Active(Player.P1).Volatiles.SubstituteHp);
        log.Add(t.Switched(P1(2)));
        log.Add(new MoveEvent(P2(1), Move("Blinding Light"), P1(2)));
        log.Add(new BoostEvent(P1(2), BoostReason.Accuracy, -1));
        log.Add(new TurnEvent(4));
        // Disappears when switching out
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Move(1)));
        Assert.False(t.Active(Player.P1).Volatiles.Substitute);
        log.Add(new MoveEvent(P2(1), Move("Blinding Light"), P1(2)));
        log.Add(new BoostEvent(P1(2), BoostReason.Accuracy, -1));
        log.Add(new MoveEvent(P1(2), Move("Decoy"), P1(2)));
        log.Add(new StartEvent(P1(2), StartReason.Substitute));
        log.Add(new TurnEvent(5));
        // Can get "free" Substitutes if 3 or less max HP
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(1, t.Active(Player.P1).Volatiles.SubstituteHp);
        t.Verify();
    }
}
