// Ported from pkmn/engine (MIT, Copyright (c) 2021-2026 pkmn contributors; see THIRD_PARTY_NOTICES.md).
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Moves that last several turns.</summary>
public class MultiTurnMoveTests
{
    private static readonly Choice Forced = Choice.Move(0);

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Charge effect")]
    public void Charge_effect()
    {
        // This attack charges on the first turn and executes on the second.
        const byte DISABLE_DURATION_2 = 1;
        const byte DISABLE_MOVE_2 = 1;
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, Hit, DISABLE_MOVE_2, DISABLE_DURATION_2, Hit],
            [new("Tidetail", "Water Shot", "Head Ram"), new("Leafsprout", "Vine Lash")],
            [new("Headduck", "Scratchy", "Water Shot", "Lockdown"), new("Inkling", "Fizz")]);
        var log = t.ExpectedLog;
        int pp = t.ExpectedCreature(P1(1)).Moves[1].PP;
        log.Add(new MoveEvent(P1(1), Move("Head Ram"), default));
        log.Add(new LastStillEvent());
        log.Add(new PrepareEvent(P1(1), Move("Head Ram")));
        log.Add(new MoveEvent(P2(1), Move("Scratchy"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 23;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        Assert.Equal(pp, t.Active(Player.P1).Moves[1].PP);
        Assert.Equal([Forced], t.Choices(Player.P1));
        Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2), Choice.Move(3)], t.Choices(Player.P2));
        log.Add(new MoveEvent(P1(1), Move("Head Ram"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 83;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Scratchy"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 23;
        log.Add(t.Damaged(P1(1)));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(1)));
        // (255/256) ** 2 * (227/256) * (229/256) * (1/39) ** 2
        Assert.Equal(pp - 1, t.Active(Player.P1).Moves[1].PP);
        Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2)], t.Choices(Player.P1));
        Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2), Choice.Move(3)], t.Choices(Player.P2));
        log.Add(new MoveEvent(P1(1), Move("Head Ram"), default));
        log.Add(new LastStillEvent());
        log.Add(new PrepareEvent(P1(1), Move("Head Ram")));
        log.Add(new MoveEvent(P2(1), Move("Lockdown"), P1(1)));
        log.Add(new StartEvent(P1(1), StartReason.Disable, Move("Head Ram")));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(3)));
        Assert.Equal(pp - 1, t.Active(Player.P1).Moves[1].PP);
        Assert.Equal(2, t.Active(Player.P1).Volatiles.DisabledSlot);
        Assert.Equal([Forced], t.Choices(Player.P1));
        Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2), Choice.Move(3)], t.Choices(Player.P2));
        log.Add(new CantEvent(P1(1), CantReason.Disable, Move("Head Ram")));
        log.Add(new MoveEvent(P2(1), Move("Lockdown"), P1(1)));
        log.Add(new FailEvent(P1(1), FailReason.None));
        log.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(3)));
        Assert.Equal(pp - 1, t.Active(Player.P1).Moves[1].PP);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Fly/Dig effect")]
    public void Fly_Dig_effect()
    {
        // This attack charges on the first turn and executes on the second. On the first turn, the user
        // avoids all attacks other than Bide, Swift, and Transform. If the user is fully paralyzed on
        // the second turn, it continues avoiding attacks until it switches out or successfully executes
        // the second turn of this move or {Fly,Dig}.
        // normal
        {
            var t = new BattleTest(
                [NoCrit, MinDamage, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit],
                [new("Crestwing", "Soar", "Grit Throw"), new("Cocoonleaf", "Stiffen")],
                [new("Lapjaw", "Heave", "Slurp"), new("Bellsprig", "Vine Lash")]);
            var log = t.ExpectedLog;
            int pp = t.ExpectedCreature(P1(1)).Moves[0].PP;
            log.Add(new MoveEvent(P1(1), Move("Soar"), default));
            log.Add(new LastStillEvent());
            log.Add(new PrepareEvent(P1(1), Move("Soar")));
            log.Add(new MoveEvent(P2(1), Move("Heave"), P1(1)));
            log.Add(new LastMissEvent());
            log.Add(new MissEvent(P2(1)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal(pp, t.Active(Player.P1).Moves[0].PP);
            Assert.Equal([Forced], t.Choices(Player.P1));
            Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2)], t.Choices(Player.P2));
            log.Add(new MoveEvent(P1(1), Move("Soar"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 79;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Heave"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 74;
            log.Add(t.Damaged(P1(1)));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(1)));
            // (242/256) * (255/256) * (211/256) * (241/256) * (1/39) ** 2
            Assert.Equal(pp - 1, t.Active(Player.P1).Moves[0].PP);
            t.Verify();
        }
        // fainting
        {
            var t = new BattleTest(
                [Hit, NoCrit, MinDamage, Hit],
                [new("Inkdrake", "Bad Venom") { Hp = 31 }, new("Ninefox", "Burrow")],
                [new("Clamlet", "Flop") { Hp = 31 }, new("Blazehound", "Flop")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Bad Venom"), P2(1)));
            t.ExpectedCreature(P2(1)).Status = Status.Poison;
            log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
            log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
            t.ExpectedCreature(P2(1)).Hp -= 16;
            log.Add(t.Damaged(P2(1), DamageReason.Poison));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(t.Switched(P1(2)));
            log.Add(t.Switched(P2(2)));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Choice.Switch(2)));
            log.Add(new MoveEvent(P1(2), Move("Burrow"), default));
            log.Add(new LastStillEvent());
            log.Add(new PrepareEvent(P1(2), Move("Burrow")));
            log.Add(new MoveEvent(P2(2), Move("Flop"), P2(2)));
            log.Add(new ActivateEvent(P2(2), ActivateReason.Splash));
            log.Add(new TurnEvent(4));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(t.Switched(P2(1)));
            t.ExpectedCreature(P2(1)).Hp = 0;
            log.Add(t.Damaged(P2(1), DamageReason.Poison));
            log.Add(new FaintEvent(P2(1), true));
            Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Pass, ChoiceType.Switch), t.Update(Forced, Choice.Switch(2)));
            log.Add(t.Switched(P2(2)));
            log.Add(new TurnEvent(5));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Pass, Choice.Switch(2)));
            log.Add(new MoveEvent(P1(2), Move("Burrow"), P2(2)));
            log.Add(new SuperEffectiveEvent(P2(2)));
            t.ExpectedCreature(P2(2)).Hp -= 141;
            log.Add(t.Damaged(P2(2)));
            log.Add(new MoveEvent(P2(2), Move("Flop"), P2(2)));
            log.Add(new ActivateEvent(P2(2), ActivateReason.Splash));
            log.Add(new TurnEvent(6));
            Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(1)));
            t.Verify();
        }
    }

    // Not a pkmn test: pkmn only tries a trapping move in the first slot, and gives Error for the others.
    [Fact]
    [Source("core.asm:MainInBattleLoop")]
    public void Binding_continues_from_any_slot_when_the_target_switches()
    {
        const byte MIN_WRAP = 0;
        var t = new BattleTest(
            [MIN_WRAP, NoCrit, MinDamage, Hit, MIN_WRAP, NoCrit, MaxDamage, Hit],
            [new("Wyrmlord", "Quickstep", "Coil")],
            [new("Spikeshell", "Shell Pinch"), new("Vineball", "Squeeze")]);
        var log = t.ExpectedLog;
        int pp = t.ExpectedCreature(P1(1)).Moves[1].PP;
        log.Add(new MoveEvent(P1(1), Move("Coil"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 10;
        log.Add(t.Damaged(P2(1)));
        log.Add(new CantEvent(P2(1), CantReason.Bound));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
        log.Add(t.Switched(P2(2)));
        log.Add(new MoveEvent(P1(1), Move("Coil"), P2(2)));
        t.ExpectedCreature(P2(2)).Hp -= 15;
        log.Add(t.Damaged(P2(2)));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Switch(2)));
        Assert.Equal(pp - 2, t.Active(Player.P1).Moves[1].PP);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Binding effect")]
    public void Binding_effect()
    {
        // The user spends two to five turns using this move. Has a 3/8 chance to last two or three
        // turns, and a 1/8 chance to last four or five turns. The damage calculated for the first turn
        // is used for every other turn. The user cannot select a move and the target cannot execute a
        // move during the effect, but both may switch out. If the user switches out, the target remains
        // unable to execute a move during that turn. If the target switches out, the user uses this
        // move again automatically, and if it had 0 PP at the time, it becomes 63. If the user or the
        // target switch out, or the user is prevented from moving, the effect ends. This move can
        // prevent the target from moving even if it has type immunity, but will not deal damage.
        const byte MIN_WRAP = 0;
        const byte MAX_WRAP = 255;
        const byte PAR_CAN = 255;
        const byte PAR_CANT = 0;
        var t = new BattleTest(
            [MIN_WRAP, NoCrit, MinDamage, Hit, MIN_WRAP, NoCrit, MaxDamage, Hit, Hit, PAR_CAN, MAX_WRAP, MAX_WRAP, NoCrit, Hit, PAR_CAN, PAR_CANT, PAR_CAN, NoCrit, MIN_WRAP, NoCrit, Hit],
            [new("Wyrmlord", "Coil", "Quickstep"), new("Flamewing", "Flame Ring", "Blaze Blast")],
            [new("Spikeshell", "Shell Pinch", "Wave Crash"), new("Vineball", "Squeeze", "Numb Dust"), new("Shadowgas", "Flop", "Dark Shade")]);
        var log = t.ExpectedLog;
        int pp = t.ExpectedCreature(P1(1)).Moves[0].PP;
        log.Add(new MoveEvent(P1(1), Move("Coil"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 10;
        log.Add(t.Damaged(P2(1)));
        log.Add(new CantEvent(P2(1), CantReason.Bound));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(pp - 1, t.Active(Player.P1).Moves[0].PP);
        Choice[] p1_choices = [Choice.Switch(2), Forced];
        Choice[] all_choices = [Choice.Switch(2), Choice.Switch(3), Choice.Move(1), Choice.Move(2)];
        Choice[] p2_choices = [Choice.Switch(2), Choice.Switch(3), Forced];
        Assert.Equal(p1_choices, t.Choices(Player.P1));
        Assert.Equal(p2_choices, t.Choices(Player.P2));
        log.Add(t.Switched(P2(2)));
        log.Add(new MoveEvent(P1(1), Move("Coil"), P2(2)));
        t.ExpectedCreature(P2(2)).Hp -= 15;
        log.Add(t.Damaged(P2(2)));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Switch(2)));
        Assert.Equal(pp - 2, t.Active(Player.P1).Moves[0].PP);
        Assert.Equal(p1_choices, t.Choices(Player.P1));
        Assert.Equal(p2_choices, t.Choices(Player.P2));
        log.Add(new MoveEvent(P1(1), Move("Coil"), P2(2)));
        t.ExpectedCreature(P2(2)).Hp -= 15;
        log.Add(t.Damaged(P2(2)));
        log.Add(new CantEvent(P2(2), CantReason.Bound));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Forced));
        Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2)], t.Choices(Player.P1));
        Assert.Equal(all_choices, t.Choices(Player.P2));
        log.Add(new MoveEvent(P1(1), Move("Quickstep"), P1(1)));
        log.Add(new BoostEvent(P1(1), BoostReason.Speed, 2));
        log.Add(new MoveEvent(P2(2), Move("Numb Dust"), P1(1)));
        t.ExpectedCreature(P1(1)).Status = Status.Paralysis;
        log.Add(new StatusEvent(P1(1), t.ExpectedCreature(P1(1)).Status, StatusReason.None));
        log.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(2)));
        Assert.Equal(t.ExpectedCreature(P1(1)).Status, t.ActualCreature(P1(1)).Status);
        Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2)], t.Choices(Player.P1));
        Assert.Equal(all_choices, t.Choices(Player.P2));
        log.Add(t.Switched(P2(3)));
        log.Add(new MoveEvent(P1(1), Move("Coil"), P2(3)));
        log.Add(new ImmuneEvent(P2(3)));
        log.Add(new TurnEvent(6));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Switch(3)));
        Assert.Equal(p1_choices, t.Choices(Player.P1));
        Assert.Equal(p2_choices, t.Choices(Player.P2));
        log.Add(new CantEvent(P2(3), CantReason.Bound));
        log.Add(new MoveEvent(P1(1), Move("Coil"), P2(3)));
        log.Add(new TurnEvent(7));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Forced));
        Assert.Equal(p1_choices, t.Choices(Player.P1));
        Assert.Equal(p2_choices, t.Choices(Player.P2));
        log.Add(new CantEvent(P2(3), CantReason.Bound));
        log.Add(new CantEvent(P1(1), CantReason.Paralysis));
        log.Add(new TurnEvent(8));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Forced));
        Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2)], t.Choices(Player.P1));
        Assert.Equal(all_choices, t.Choices(Player.P2));
        log.Add(new MoveEvent(P2(3), Move("Flop"), P2(3)));
        log.Add(new ActivateEvent(P2(3), ActivateReason.Splash));
        log.Add(new MoveEvent(P1(1), Move("Coil"), P2(3)));
        log.Add(new ImmuneEvent(P2(3)));
        log.Add(new TurnEvent(9));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        log.Add(t.Switched(P1(2)));
        log.Add(new TurnEvent(10));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Switch(2), Forced));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Thrashing effect")]
    public void Thrashing_effect()
    {
        // Whether or not this move is successful, the user spends three or four turns locked into this
        // move and becomes confused immediately after its move on the last turn of the effect, even if
        // it is already confused. If the user is prevented from moving, the effect ends without causing
        // confusion. During the effect, this move's accuracy is overwritten every turn with the current
        // calculated accuracy including stat stage changes, but not to less than 1/256 or more than
        // 255/256.
        const byte THRASH_3 = 0;
        const byte CFZ_5 = 3;
        const byte CFZ_CAN = 0;
        const byte PAR_CAN = 255;
        const byte PAR_CANT = 0;
        // normal
        {
            var t = new BattleTest(
                [THRASH_3, NoCrit, MinDamage, Hit, Hit, CFZ_5, CFZ_CAN, NoCrit, MinDamage, Miss, THRASH_3, NoCrit, MinDamage, Miss, CFZ_CAN, CFZ_5, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, CFZ_CAN, Hit, PAR_CANT, CFZ_CAN, PAR_CAN, THRASH_3, NoCrit, MaxDamage, Hit],
                [new("Hornking", "Rampage", "Static Pulse"), new("Hornqueen", "Venom Jab")],
                [new("Rotbloom", "Petal Storm", "Dizzy Light"), new("Bellmaw", "Sharp Leaf")]);
            var log = t.ExpectedLog;
            int pp = t.ExpectedCreature(P1(1)).Moves[0].PP;
            log.Add(new MoveEvent(P1(1), Move("Rampage"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 68;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Dizzy Light"), P1(1)));
            log.Add(new StartEvent(P1(1), StartReason.Confusion));
            log.Add(new TurnEvent(2));
            // Thrashing locks user in for 3-4 turns
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(2)));
            Assert.Equal(pp - 1, t.Active(Player.P1).Moves[0].PP);
            Assert.True(t.Active(Player.P1).Volatiles.Confusion);
            Assert.Equal(5, t.Active(Player.P1).Volatiles.ConfusionTurns);
            Assert.Equal([Forced], t.Choices(Player.P1));
            Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2)], t.Choices(Player.P2));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Confusion));
            log.Add(new MoveEvent(P1(1), Move("Rampage"), P2(1)));
            log.Add(new LastMissEvent());
            log.Add(new MissEvent(P1(1)));
            log.Add(new MoveEvent(P2(1), Move("Petal Storm"), P1(1)));
            log.Add(new LastMissEvent());
            log.Add(new MissEvent(P2(1)));
            log.Add(new TurnEvent(3));
            // Thrashing locks you in whether you hit or not
            Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(1)));
            Assert.Equal(pp - 1, t.Active(Player.P1).Moves[0].PP);
            Assert.True(t.Active(Player.P1).Volatiles.Confusion);
            Assert.Equal(4, t.Active(Player.P1).Volatiles.ConfusionTurns);
            Assert.Equal([Forced], t.Choices(Player.P1));
            Assert.Equal([Forced], t.Choices(Player.P2));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Confusion));
            log.Add(new MoveEvent(P1(1), Move("Rampage"), P2(1)));
            log.Add(new StartEvent(P1(1), StartReason.ConfusionSilent));
            t.ExpectedCreature(P2(1)).Hp -= 68;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Petal Storm"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 91;
            log.Add(t.Damaged(P1(1)));
            log.Add(new TurnEvent(4));
            // Thrashing confuses you even if already confused
            Assert.Equal(BattleResult.Default, t.Update(Forced, Forced));
            // (3/4) * (1/2) ** 2 * (255/256) ** 2 * (214/256) * (231/256) * (1/39) ** 2
            Assert.Equal(pp - 1, t.Active(Player.P1).Moves[0].PP);
            Assert.True(t.Active(Player.P1).Volatiles.Confusion);
            Assert.Equal(5, t.Active(Player.P1).Volatiles.ConfusionTurns);
            Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2)], t.Choices(Player.P1));
            Assert.Equal([Forced], t.Choices(Player.P2));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Confusion));
            log.Add(new MoveEvent(P1(1), Move("Static Pulse"), P2(1)));
            t.ExpectedCreature(P2(1)).Status = Status.Paralysis;
            log.Add(new StatusEvent(P2(1), t.ExpectedCreature(P2(1)).Status, StatusReason.None));
            log.Add(new CantEvent(P2(1), CantReason.Paralysis));
            log.Add(new TurnEvent(5));
            // Thrashing doesn't confuse you if the user is prevented from moving
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Forced));
            Assert.False(t.Active(Player.P2).Volatiles.Confusion);
            Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2)], t.Choices(Player.P1));
            Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2)], t.Choices(Player.P2));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Confusion));
            log.Add(new MoveEvent(P1(1), Move("Static Pulse"), P2(1)));
            log.Add(new FailEvent(P2(1), FailReason.Paralysis));
            log.Add(new MoveEvent(P2(1), Move("Petal Storm"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 108;
            log.Add(t.Damaged(P1(1)));
            log.Add(new TurnEvent(6));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Choice.Move(1)));
            // (3/4) ** 2 * (1/2) * (255/256) * (231/256) * (1/39)
            t.Verify();
        }
        // immune
        {
            var t = new BattleTest(
                [THRASH_3, NoCrit, MinDamage, Hit, NoCrit, Hit, CFZ_5, NoCrit, Hit],
                [new("Furyape", "Rampage", "Scratchy")],
                [new("Scythewing", "Slice"), new("Hornfin", "Water Shot"), new("Wispgas", "Flop")]);
            var log = t.ExpectedLog;
            log.Add(t.Switched(P2(2)));
            log.Add(new MoveEvent(P1(1), Move("Rampage"), P2(2)));
            t.ExpectedCreature(P2(2)).Hp -= 77;
            log.Add(t.Damaged(P2(2)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Switch(2)));
            log.Add(t.Switched(P2(3)));
            log.Add(new MoveEvent(P1(1), Move("Rampage"), P2(3)));
            log.Add(new ImmuneEvent(P2(3)));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Switch(3)));
            log.Add(new MoveEvent(P2(3), Move("Flop"), P2(3)));
            log.Add(new ActivateEvent(P2(3), ActivateReason.Splash));
            log.Add(new MoveEvent(P1(1), Move("Rampage"), P2(3)));
            log.Add(new StartEvent(P1(1), StartReason.ConfusionSilent));
            log.Add(new ImmuneEvent(P2(3)));
            log.Add(new TurnEvent(4));
            Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(1)));
            Assert.True(t.Active(Player.P1).Volatiles.Confusion);
            Assert.Equal(5, t.Active(Player.P1).Volatiles.ConfusionTurns);
            t.Verify();
        }
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: HyperBeam effect")]
    public void HyperBeam_effect()
    {
        // If this move is successful, the user must recharge on the following turn and cannot select a
        // move, unless the target or its substitute was knocked out by this move.
        var t = new BattleTest(
            [NoCrit, MaxDamage, Hit, NoCrit, MaxDamage, Hit, NoCrit, MinDamage, Hit],
            [new("Bullhorn", "Overload Beam", "Belly Flop"), new("Palmhead", "Drowse Dust")],
            [new("Voltfox", "Decoy", "Flop"), new("Puffnurse", "Flop", "Egg Mend")]);
        var log = t.ExpectedLog;
        int pp = t.ExpectedCreature(P1(1)).Moves[0].PP;
        log.Add(new MoveEvent(P2(1), Move("Decoy"), P2(1)));
        log.Add(new StartEvent(P2(1), StartReason.Substitute));
        t.ExpectedCreature(P2(1)).Hp -= 83;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P1(1), Move("Overload Beam"), P2(1)));
        log.Add(new EndEvent(P2(1), EndReason.Substitute));
        log.Add(new TurnEvent(2));
        // Doesn't require a recharge if it knocks out a Substitute
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal(pp - 1, t.Active(Player.P1).Moves[0].PP);
        Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2)], t.Choices(Player.P1));
        Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2)], t.Choices(Player.P2));
        log.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        log.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        log.Add(new MoveEvent(P1(1), Move("Overload Beam"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp = 0;
        log.Add(t.Damaged(P2(1)));
        log.Add(new FaintEvent(P2(1), true));
        // Doesn't require a recharge if it knocks out opponent
        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Pass, ChoiceType.Switch), t.Update(Choice.Move(1), Choice.Move(2)));
        Assert.Equal(pp - 2, t.Active(Player.P1).Moves[0].PP);
        log.Add(t.Switched(P2(2)));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Pass, Choice.Switch(2)));
        Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2)], t.Choices(Player.P1));
        Assert.Equal([Choice.Move(1), Choice.Move(2)], t.Choices(Player.P2));
        log.Add(new MoveEvent(P1(1), Move("Overload Beam"), P2(2)));
        t.ExpectedCreature(P2(2)).Hp -= 442;
        log.Add(t.Damaged(P2(2)));
        log.Add(new MustRechargeEvent(P1(1)));
        log.Add(new MoveEvent(P2(2), Move("Flop"), P2(2)));
        log.Add(new ActivateEvent(P2(2), ActivateReason.Splash));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        Assert.Equal([Forced], t.Choices(Player.P1));
        Assert.Equal([Choice.Move(1), Choice.Move(2)], t.Choices(Player.P2));
        log.Add(new CantEvent(P1(1), CantReason.Recharge));
        log.Add(new MoveEvent(P2(2), Move("Flop"), P2(2)));
        log.Add(new ActivateEvent(P2(2), ActivateReason.Splash));
        log.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(1)));
        Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2)], t.Choices(Player.P1));
        Assert.Equal([Choice.Move(1), Choice.Move(2)], t.Choices(Player.P2));
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Rage effect")]
    public void Rage_effect()
    {
        // Once this move is successfully used, the user automatically uses this move every turn and can
        // no longer switch out. During the effect, the user's Attack is raised by 1 stage every time it
        // is hit by the opposing Pokemon, and this move's accuracy is overwritten every turn with the
        // current calculated accuracy including stat stage changes, but not to less than 1/256 or more
        // than 255/256.
        const byte DISABLE_MOVE_1 = 0;
        const byte DISABLE_DURATION_5 = 4;
        var t = new BattleTest(
            [NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, NoCrit, MinDamage, Hit, Miss, NoCrit, MinDamage, Hit, Hit, DISABLE_MOVE_1, DISABLE_DURATION_5, NoCrit, MinDamage, Miss, NoCrit, MaxDamage, Hit],
            [new("Emberclaw", "Fume", "Flame Jet"), new("Twinbird", "Drill Beak")],
            [new("Slimeblob", "Thump", "Lockdown", "Blow Up"), new("Stingjelly", "Wave Crash")]);
        var log = t.ExpectedLog;
        log.Add(new MoveEvent(P1(1), Move("Fume"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 17;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Thump"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp -= 35;
        log.Add(t.Damaged(P1(1)));
        log.Add(new BoostEvent(P1(1), BoostReason.Rage, 1));
        log.Add(new TurnEvent(2));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
        // (255/256) ** 2 * (216/256) * (244/256) * (1/39) ** 2
        Assert.Equal(1, t.Active(Player.P1).Boosts.Attack);
        Assert.Equal([Forced], t.Choices(Player.P1));
        log.Add(new MoveEvent(P1(1), Move("Fume"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 25;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Lockdown"), P1(1)));
        log.Add(new BoostEvent(P1(1), BoostReason.Rage, 1));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        log.Add(new TurnEvent(3));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(2)));
        Assert.Equal(2, t.Active(Player.P1).Boosts.Attack);
        Assert.Equal([Forced], t.Choices(Player.P1));
        log.Add(new MoveEvent(P1(1), Move("Fume"), P2(1)));
        t.ExpectedCreature(P2(1)).Hp -= 34;
        log.Add(t.Damaged(P2(1)));
        log.Add(new MoveEvent(P2(1), Move("Lockdown"), P1(1)));
        log.Add(new BoostEvent(P1(1), BoostReason.Rage, 1));
        log.Add(new StartEvent(P1(1), StartReason.Disable, Move("Fume")));
        log.Add(new TurnEvent(4));
        Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(2)));
        Assert.Equal(3, t.Active(Player.P1).Boosts.Attack);
        Assert.Equal([Forced], t.Choices(Player.P1));
        log.Add(new CantEvent(P1(1), CantReason.Disable, Move("Fume")));
        log.Add(new MoveEvent(P2(1), Move("Blow Up"), P1(1)));
        log.Add(new LastMissEvent());
        log.Add(new MissEvent(P2(1)));
        log.Add(new BoostEvent(P1(1), BoostReason.Rage, 1));
        t.ExpectedCreature(P2(1)).Hp = 0;
        log.Add(new FaintEvent(P2(1), true));
        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Pass, ChoiceType.Switch), t.Update(Forced, Choice.Move(3)));
        Assert.Equal(4, t.Active(Player.P1).Boosts.Attack);
        log.Add(t.Switched(P2(2)));
        log.Add(new TurnEvent(5));
        Assert.Equal(BattleResult.Default, t.Update(Choice.Pass, Choice.Switch(2)));
        log.Add(new MoveEvent(P2(2), Move("Wave Crash"), P1(1)));
        log.Add(new SuperEffectiveEvent(P1(1)));
        t.ExpectedCreature(P1(1)).Hp = 0;
        log.Add(t.Damaged(P1(1)));
        log.Add(new FaintEvent(P1(1), true));
        Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Switch, ChoiceType.Pass), t.Update(Forced, Choice.Move(1)));
        Assert.Equal(31, t.Active(Player.P1).Moves[0].PP);
        t.Verify();
    }

    [Fact]
    [PortedFrom("pkmn/engine gen1/test.zig: Bide effect")]
    public void Bide_effect()
    {
        // The user spends two or three turns locked into this move and then, on the second or third
        // turn after using this move, the user attacks the opponent, inflicting double the damage in HP
        // it lost during those turns. This move ignores type immunity and cannot be avoided even if the
        // target is using Dig or Fly. The user can choose to switch out during the effect. If the user
        // switches out or is prevented from moving during this move's use, the effect ends. During the
        // effect, if the opposing Pokemon switches out or uses Confuse Ray, Conversion, Focus Energy,
        // Glare, Haze, Leech Seed, Light Screen, Mimic, Mist, Poison Gas, Poison Powder, Recover,
        // Reflect, Rest, Soft-Boiled, Splash, Stun Spore, Substitute, Supersonic, Splash, Thunder
        // Wave, Toxic, or Transform, the previous damage dealt to the user will be added to the total.
        {
            const byte BIDE_3 = 255;
            const byte CFZ_3 = 1;
            const byte CFZ_CAN = 0;
            var t = new BattleTest(
                [BIDE_3, Hit, Hit, NoCrit, MinDamage, Hit, BIDE_3, Hit, Hit, CFZ_3, CFZ_CAN],
                [new("Puffnurse", "Grudge Wait", "Flop"), new("Stonecoil", "Grudge Wait")],
                [new("Magnetling", "Sonic Ping"), new("Tripledig", "Burrow"), new("Haunthand", "Dark Shade", "Dizzy Light")]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Grudge Wait"), P1(1)));
            log.Add(new StartEvent(P1(1), StartReason.Bide));
            log.Add(new MoveEvent(P2(1), Move("Sonic Ping"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 20;
            log.Add(t.Damaged(P1(1)));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            Assert.Equal([Choice.Switch(2), Forced], t.Choices(Player.P1));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Bide));
            log.Add(new MoveEvent(P2(1), Move("Sonic Ping"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 20;
            log.Add(t.Damaged(P1(1)));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(1)));
            log.Add(t.Switched(P2(2)));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Bide));
            log.Add(new TurnEvent(4));
            Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Switch(2)));
            log.Add(new MoveEvent(P2(2), Move("Burrow"), default));
            log.Add(new LastStillEvent());
            log.Add(new PrepareEvent(P2(2), Move("Burrow")));
            log.Add(new EndEvent(P1(1), EndReason.Bide));
            t.ExpectedCreature(P2(2)).Hp -= 120;
            log.Add(t.Damaged(P2(2)));
            log.Add(new TurnEvent(5));
            Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(1)));
            Assert.Equal([Choice.Switch(2), Choice.Move(1), Choice.Move(2)], t.Choices(Player.P1));
            log.Add(new MoveEvent(P2(2), Move("Burrow"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 256;
            log.Add(t.Damaged(P1(1)));
            log.Add(new MoveEvent(P1(1), Move("Grudge Wait"), P1(1)));
            log.Add(new StartEvent(P1(1), StartReason.Bide));
            log.Add(new TurnEvent(6));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Forced));
            log.Add(t.Switched(P2(3)));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Bide));
            log.Add(new TurnEvent(7));
            Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Switch(3)));
            log.Add(new MoveEvent(P2(3), Move("Dark Shade"), P1(1)));
            t.ExpectedCreature(P1(1)).Hp -= 100;
            log.Add(t.Damaged(P1(1)));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Bide));
            log.Add(new TurnEvent(8));
            Assert.Equal(BattleResult.Default, t.Update(Forced, Choice.Move(1)));
            log.Add(new MoveEvent(P2(3), Move("Dizzy Light"), P1(1)));
            log.Add(new StartEvent(P1(1), StartReason.Confusion));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Confusion));
            log.Add(new EndEvent(P1(1), EndReason.Bide));
            t.ExpectedCreature(P2(3)).Hp = 0;
            log.Add(t.Damaged(P2(3)));
            log.Add(new FaintEvent(P2(3), true));
            Assert.Equal(new BattleResult(ResultType.None, ChoiceType.Pass, ChoiceType.Switch), t.Update(Forced, Choice.Move(2)));
            Assert.Equal(14, t.ActualCreature(P1(1)).Moves[0].PP);
            t.Verify();
        }
        // failure
        {
            const byte BIDE_2 = 0;
            var t = new BattleTest(
                [Hit, BIDE_2],
                [new("Tidetail", "Body Toss", "Flop")],
                [new("Pincerbug", "Grudge Wait") { Level = 50 }]);
            var log = t.ExpectedLog;
            log.Add(new MoveEvent(P1(1), Move("Body Toss"), P2(1)));
            t.ExpectedCreature(P2(1)).Hp -= 100;
            log.Add(t.Damaged(P2(1)));
            log.Add(new MoveEvent(P2(1), Move("Grudge Wait"), P2(1)));
            log.Add(new StartEvent(P2(1), StartReason.Bide));
            log.Add(new TurnEvent(2));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(1), Choice.Move(1)));
            log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
            log.Add(new ActivateEvent(P2(1), ActivateReason.Bide));
            log.Add(new TurnEvent(3));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Forced));
            log.Add(new MoveEvent(P1(1), Move("Flop"), P1(1)));
            log.Add(new ActivateEvent(P1(1), ActivateReason.Splash));
            log.Add(new EndEvent(P2(1), EndReason.Bide));
            log.Add(new FailEvent(P2(1), FailReason.None));
            log.Add(new TurnEvent(4));
            Assert.Equal(BattleResult.Default, t.Update(Choice.Move(2), Forced));
            t.Verify();
        }
    }
}
