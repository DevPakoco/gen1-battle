using Gen1Battle.Logging;
using Gen1Battle.State;

namespace Gen1Battle.Demo;

/// <summary>Turns battle events into text. A game would update its screen here instead.</summary>
internal sealed class ConsoleBattleLog(Battle battle) : IBattleLog
{
    public void Write(BattleEvent e)
    {
        string? text = Describe(e);
        if (text is not null)
        {
            Console.WriteLine(text);
        }
    }

    /// <summary>The active creature's name, HP and status.</summary>
    public string Summary(Player player)
    {
        Creature c = battle.GetSide(player).Stored;
        string status = c.Status == Status.None ? "" : $" {Status.Name(c.Status)}";
        return $"{c.Species.Name} {c.Hp}/{c.Stats.Hp} HP{status}";
    }

    private string? Describe(BattleEvent e) => e switch
    {
        TurnEvent t => $"{Environment.NewLine}--- Turn {t.Number} ---",
        SwitchEvent s when s.Who.Player == Player.P1 => $"Go, {Name(s.Who)}!",
        SwitchEvent s => $"The foe sends out {battle.Data.GetSpecies(s.Species).Name}!",
        MoveEvent m => $"{Name(m.Source)} uses {battle.Data.GetMove(m.Move).Name}!",
        ItemEvent i => $"{battle.Data.GetItem(i.Item).Name} is used on {Name(i.Target)}!",
        DamageEvent d => $"  {Name(d.Who)} {Cause(d.Reason)} ({d.Hp}/{d.MaxHp} HP)",
        HealEvent h => $"  {Name(h.Who)} recovers HP ({h.Hp}/{h.MaxHp} HP)",
        FaintEvent f => $"{Name(f.Who)} faints!",
        CritEvent => "  Critical hit!",
        SuperEffectiveEvent => "  It's super effective!",
        ResistedEvent => "  It's not very effective...",
        ImmuneEvent i => $"  It doesn't affect {Name(i.Who)}.",
        MissEvent => "  It misses!",
        FailEvent => "  It fails!",
        StatusEvent s => $"  {Name(s.Who)} {StatusText(s.Status)}!",
        CureStatusEvent c => $"  {Name(c.Who)} is cured.",
        CantEvent c => $"{Name(c.Who)} can't move ({c.Reason}).",
        BoostEvent b => $"  {Name(b.Who)}'s {b.Stat} {(b.Amount > 0 ? "rises" : "falls")}!",
        StartEvent { Reason: StartReason.Confusion or StartReason.ConfusionSilent } s => $"  {Name(s.Who)} is confused!",
        StartEvent s => $"  {Name(s.Who)}: {s.Reason} starts.",
        ActivateEvent { Reason: ActivateReason.Confusion } a => $"{Name(a.Who)} is confused...",
        EndEvent { Reason: EndReason.Confusion } x => $"{Name(x.Who)} is no longer confused.",
        _ => null,
    };

    private string Name(Ident who)
    {
        string name = battle.GetSide(who.Player).Party[who.Index - 1].Species.Name;
        return who.Player == Player.P1 ? name : $"Foe {name}";
    }

    private static string Cause(DamageReason reason) => reason switch
    {
        DamageReason.Poison => "is hurt by poison",
        DamageReason.Burn => "is hurt by its burn",
        DamageReason.Confusion => "hurts itself in its confusion",
        DamageReason.RecoilOf => "is hurt by recoil",
        _ => "takes damage",
    };

    private static string StatusText(byte status) =>
        Status.IsAsleep(status) ? "falls asleep"
        : Status.IsPoisoned(status) ? "is poisoned"
        : Status.IsBurned(status) ? "is burned"
        : Status.IsFrozen(status) ? "is frozen"
        : "is paralysed";
}
