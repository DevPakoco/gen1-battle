using Gen1Battle.Data;
using Gen1Battle.Logging;
using Gen1Battle.State;
using static Gen1Battle.Tests.BattleTest;
using static Gen1Battle.Tests.Roll;

namespace Gen1Battle.Tests;

/// <summary>Using items. Each test gives Player 1 a bag; Player 2's creature usually does nothing.</summary>
public class ItemTests
{
    private static readonly CreatureSetup Idle = new("Puffnurse", "Flop");

    [Fact]
    public void Players_without_a_bag_have_no_items()
    {
        var t = new BattleTest([new("Gnawrat", "Flop") { Hp = 1 }], [Idle]);
        t.Start();
        Assert.Empty(t.Items(Player.P1));
        Assert.Throws<ArgumentException>(() => t.Battle.Update(Choice.Item(1), Choice.Move(1)));
    }

    [Fact]
    [Source("item_effects.asm:ItemUseMedicine")]
    public void Healing_item_restores_HP_and_is_used_up()
    {
        // Puffnurse is slower, but items always come first.
        var t = new BattleTest([], [new("Puffnurse", "Flop") { Hp = 100 }], [new("Gnawrat", "Flop")], [new("Tonic")]);
        t.Start();

        t.ExpectedLog.Add(new ItemEvent(Player.P1, Item("Tonic"), P1(1)));
        t.ExpectedCreature(P1(1)).Hp += 20;
        t.ExpectedLog.Add(t.Healed(P1(1)));
        FoeFlops(t);

        t.Update(Choice.Item(1), Choice.Move(1));
        t.Verify();
        Assert.Equal(0, t.Battle.GetSide(Player.P1).Bag[0].Count);
        Assert.Empty(t.Items(Player.P1));
    }

    [Fact]
    [Source("item_effects.asm:ItemUseMedicine")]
    public void Only_lists_items_that_would_do_something()
    {
        var t = new BattleTest(
            [],
            [new("Gnawrat", "Flop"), new("Gnawrat", "Flop") { Hp = 1 }, new("Gnawrat", "Flop") { Hp = 0 }, new("Gnawrat", "Flop") { Status = Status.Poison }],
            [Idle],
            [new("Tonic"), new("Cure-All Tonic"), new("Spark of Life"), new("Burn Salve"), new("Venom Salve"), new("Attack Drops")]);
        t.Start();

        Assert.Equal(
            new[] { Choice.Item(1, 2), Choice.Item(2, 2), Choice.Item(2, 4), Choice.Item(3, 3), Choice.Item(5, 4), Choice.Item(6) },
            t.Items(Player.P1));
        Assert.Empty(t.Items(Player.P1, ChoiceType.Switch)); // Replacing a fainted creature.
        Assert.Empty(t.Items(Player.P1, ChoiceType.Pass));
    }

    [Theory]
    [InlineData("Spark of Life", 2)]
    [InlineData("Flame of Life", 1)]
    [Source("item_effects.asm:ItemUseMedicine")]
    public void Revives_a_fainted_creature(string item, int divisor)
    {
        var t = new BattleTest([], [new("Gnawrat", "Flop"), new("Gnawrat", "Flop") { Hp = 0 }], [Idle], [new(item)]);
        t.Start();

        Creature fainted = t.ExpectedCreature(P1(2));
        fainted.Hp = (ushort)(fainted.Stats.Hp / divisor);
        t.ExpectedLog.Add(new ItemEvent(Player.P1, Item(item), P1(2)));
        t.ExpectedLog.Add(t.Healed(P1(2)));
        FoeFlops(t);

        t.Update(Choice.Item(1, 2), Choice.Move(1));
        t.Verify();
        Assert.Contains(Choice.Switch(2), t.Choices(Player.P1));
    }

    // GLITCH: the stat goes back to normal, but its stage stays.
    [Fact]
    [Source("item_effects.asm:ItemUseMedicine")]
    public void Curing_a_status_undoes_stat_changes_but_not_their_stages()
    {
        var t = new BattleTest([], [new("Gnawrat", "Blade Dance") { Status = Status.Burn }], [Idle], [new("Burn Salve")]);
        t.Battle.Update(Choice.Pass, Choice.Pass);
        Assert.Equal(t.Battle.GetSide(Player.P1).Stored.Stats.Attack / 2, t.Active(Player.P1).Stats.Attack);
        t.Battle.Update(Choice.Move(1), Choice.Move(1));
        Assert.NotEqual(t.Battle.GetSide(Player.P1).Stored.Stats, t.Active(Player.P1).Stats);

        t.Battle.Update(Choice.Item(1), Choice.Move(1));
        Assert.Equal(Status.None, t.ActualCreature(P1(1)).Status);
        Assert.Equal(t.Battle.GetSide(Player.P1).Stored.Stats, t.Active(Player.P1).Stats);
        Assert.Equal(2, t.Active(Player.P1).Boosts.Attack);
    }

    // GLITCH: a Full Restore only fixes the Speed lost to paralysis if the creature has all its HP.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Source("item_effects.asm:ItemUseMedicine")]
    public void Full_restore_keeps_the_paralysis_penalty_unless_HP_is_full(bool hurt)
    {
        var t = new BattleTest([], [new("Gnawrat", "Flop") { Status = Status.Paralysis, Hp = hurt ? 1 : null }], [Idle], [new("Cure-All Tonic")]);
        t.Battle.Update(Choice.Pass, Choice.Pass);
        t.Battle.Update(Choice.Item(1), Choice.Move(1));

        Creature creature = t.ActualCreature(P1(1));
        Assert.Equal((creature.Stats.Hp, Status.None), (creature.Hp, creature.Status));
        Assert.Equal(hurt ? creature.Stats.Speed / 4 : creature.Stats.Speed, t.Active(Player.P1).Stats.Speed);
    }

    [Theory]
    [InlineData("Attack Drops", BoostReason.Attack)]
    [InlineData("Defense Drops", BoostReason.Defense)]
    [InlineData("Speed Drops", BoostReason.Speed)]
    [InlineData("Special Drops", BoostReason.Special)]
    [Source("item_effects.asm:ItemUseXStat")]
    public void X_items_raise_a_stat(string item, BoostReason stat)
    {
        var t = new BattleTest([], [new("Puffnurse", "Flop")], [new("Gnawrat", "Flop")], [new(item)]);
        t.Start();
        t.ExpectedLog.Add(new ItemEvent(Player.P1, Item(item), P1(1)));
        t.ExpectedLog.Add(new BoostEvent(P1(1), stat, 1));
        FoeFlops(t);

        t.Update(Choice.Item(1), Choice.Move(1));
        t.Verify();
    }

    [Fact]
    [Source("core.asm:MoveHitTest")]
    public void X_Accuracy_skips_the_accuracy_roll_until_Haze()
    {
        // Doze Dust rolls only its sleep length, not its accuracy.
        var t = new BattleTest([SleepTurns(1)], [new("Gnawrat", "Doze Dust", "Fog")], [Idle], [new("Aim Drops")]);
        t.Battle.Update(Choice.Pass, Choice.Pass);
        t.Battle.Update(Choice.Item(1), Choice.Move(1));
        t.Battle.Update(Choice.Move(1), Choice.Move(1));
        t.Random.AssertExhausted();
        Assert.True(t.Active(Player.P1).Volatiles.XAccuracy);

        t.Battle.Update(Choice.Move(2), Choice.Move(1));
        Assert.False(t.Active(Player.P1).Volatiles.XAccuracy);
    }

    [Fact]
    [Source("item_effects.asm:ItemUseGuardSpec")]
    [Source("item_effects.asm:ItemUseDireHit")]
    public void Guard_Spec_and_Dire_Hit_work_like_the_moves()
    {
        var t = new BattleTest([], [new("Gnawrat", "Flop")], [Idle], [new("Guard Drops"), new("Crit Drops")]);
        t.Battle.Update(Choice.Pass, Choice.Pass);
        t.Battle.Update(Choice.Item(1), Choice.Move(1));
        t.Battle.Update(Choice.Item(2), Choice.Move(1));
        Assert.True(t.Active(Player.P1).Volatiles.Mist);
        Assert.True(t.Active(Player.P1).Volatiles.FocusEnergy);
    }

    [Fact]
    [Source("item_effects.asm:ItemUsePokeFlute")]
    public void Flute_wakes_everyone_and_is_never_used_up()
    {
        byte asleep = Status.Sleep(5);
        var t = new BattleTest(
            [],
            [new("Gnawrat", "Flop"), new("Gnawrat", "Flop") { Status = asleep }],
            [new("Puffnurse", "Flop") { Status = asleep }],
            [new("Wake Horn")]);
        t.Start();

        t.ExpectedLog.Add(new ItemEvent(Player.P1, Item("Wake Horn"), P1(1)));
        t.ExpectedLog.Add(new CureStatusEvent(P1(2), asleep, CureStatusReason.Message));
        t.ExpectedLog.Add(new CureStatusEvent(P2(1), asleep, CureStatusReason.Message));
        t.ExpectedLog.Add(new TurnEvent(2)); // Player 2 had no move to choose, so its creature does nothing.
        t.Update(Choice.Item(1), Choice.Move(0));

        t.ExpectedLog.Add(new ItemEvent(Player.P1, Item("Wake Horn"), P1(1)));
        FoeFlops(t, turn: 3);
        t.Update(Choice.Item(1), Choice.Move(1));
        t.Verify();
    }

    [Fact]
    [Source("item_effects.asm:ItemUsePPRestore")]
    public void Ether_restores_PP_up_to_the_maximum()
    {
        // Bump has 35 PP, and 42 with one PP Up.
        var t = new BattleTest(
            [],
            [new("Gnawrat", "Bump", "Flop") { PP = [1, 35], PPUps = [1, 0] }],
            [Idle],
            [new("Focus Tea", 9), new("Strong Focus Tea", 9), new("Mind Tea")]);
        t.Battle.Update(Choice.Pass, Choice.Pass);
        Assert.Equal(
            new[] { Choice.Item(1, 1, 1), Choice.Item(1, 1, 2), Choice.Item(2, 1, 1), Choice.Item(2, 1, 2), Choice.Item(3) },
            t.Items(Player.P1));

        t.Battle.Update(Choice.Item(1, 1, 1), Choice.Move(1));
        Assert.Equal((11, 35), PP());
        t.Battle.Update(Choice.Item(3), Choice.Move(1));
        Assert.Equal((21, 40), PP());
        t.Battle.Update(Choice.Item(2, 1, 1), Choice.Move(1));
        Assert.Equal((42, 40), PP());

        // GLITCH: a Max Ether can be wasted on a move with full PP if it has PP Ups.
        Assert.Equal(new[] { Choice.Item(2, 1, 1) }, t.Items(Player.P1));

        (int, int) PP()
        {
            MoveSlot[] active = t.Active(Player.P1).Moves;
            Assert.Equal(t.ActualCreature(P1(1)).Moves, active);
            return (active[0].PP, active[1].PP);
        }
    }

    [Fact]
    [Source("item_effects.asm:ItemUsePPRestore")]
    public void Ether_does_not_work_on_a_transformed_creature()
    {
        var t = new BattleTest([], [new("Gnawrat", "Morph")], [Idle], [new("Focus Tea")]);
        t.Battle.Update(Choice.Pass, Choice.Pass);
        t.Battle.Update(Choice.Move(1), Choice.Move(1));
        Assert.Empty(t.Items(Player.P1));
    }

    [Fact]
    [Source("core.asm:MainInBattleLoop")]
    public void Poison_hurts_when_the_item_user_would_have_moved()
    {
        var t = new BattleTest([], [new("Puffnurse", "Flop") { Status = Status.Poison }], [new("Gnawrat", "Flop")], [new("Attack Drops")]);
        t.Start();

        t.ExpectedLog.Add(new ItemEvent(Player.P1, Item("Attack Drops"), P1(1)));
        t.ExpectedLog.Add(new BoostEvent(P1(1), BoostReason.Attack, 1));
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        t.ExpectedLog.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        t.ExpectedCreature(P1(1)).Hp -= (ushort)(t.ExpectedCreature(P1(1)).Stats.Hp / 16);
        t.ExpectedLog.Add(t.Damaged(P1(1), DamageReason.Poison));
        t.ExpectedLog.Add(new TurnEvent(2));

        t.Update(Choice.Item(1), Choice.Move(1));
        t.Verify();
    }

    [Fact]
    [Source("core.asm:UseBagItem")]
    public void Trapping_move_goes_on_while_its_user_uses_items()
    {
        // Two attacks in total: the item uses up the second one.
        var t = new BattleTest([0, NoCrit, MinDamage, Hit], [new("Gnawrat", "Coil")], [Idle], [new("Attack Drops")]);
        t.Battle.Update(Choice.Pass, Choice.Pass);
        t.Battle.Update(Choice.Move(1), Choice.Move(1));
        Assert.True(t.Active(Player.P1).Volatiles.Binding);

        ushort hp = t.ActualCreature(P2(1)).Hp;
        t.Battle.Update(Choice.Item(1), Choice.Move(0));
        Assert.False(t.Active(Player.P1).Volatiles.Binding);
        Assert.Equal(hp, t.ActualCreature(P2(1)).Hp);
        Assert.Equal(new[] { Choice.Move(1) }, t.Choices(Player.P2));
    }

    [Fact]
    [Source("core.asm:MainInBattleLoop")]
    public void No_items_while_recharging()
    {
        var t = new BattleTest([NoCrit, MinDamage, Hit], [new("Gnawrat", "Overload Beam")], [Idle], [new("Attack Drops")]);
        t.Battle.Update(Choice.Pass, Choice.Pass);
        t.Battle.Update(Choice.Move(1), Choice.Move(1));
        Assert.Empty(t.Items(Player.P1));
    }

    [Fact]
    public void Item_made_useless_by_the_other_player_is_kept()
    {
        var t = new BattleTest(
            [],
            [new("Gnawrat", "Flop")],
            [new("Puffnurse", "Flop") { Status = Status.Sleep(5) }],
            [new("Wake Horn")],
            [new("Wake Salve")]);
        t.Battle.Update(Choice.Pass, Choice.Pass);
        t.Battle.Update(Choice.Item(1), Choice.Item(1));
        Assert.Equal(1, t.Battle.GetSide(Player.P2).Bag[0].Count);
    }

    private static void FoeFlops(BattleTest t, ushort turn = 2)
    {
        t.ExpectedLog.Add(new MoveEvent(P2(1), Move("Flop"), P2(1)));
        t.ExpectedLog.Add(new ActivateEvent(P2(1), ActivateReason.Splash));
        t.ExpectedLog.Add(new TurnEvent(turn));
    }
}
