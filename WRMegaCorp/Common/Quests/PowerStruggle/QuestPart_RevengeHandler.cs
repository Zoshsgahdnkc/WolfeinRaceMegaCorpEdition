using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace WRMegaCorp;

public class QuestPart_RevengeHandler: QuestPartActivable
{
    public Pawn rival;
    public string signalHackComplete;
    public string signalDestroyed;
    public string signalTerminalSpawned;
    // 每500秒（游戏4小时）检测一次，随机召唤军企袭击。此数值越高概率越高，做成保底机制。
    public int timesWithoutAttack = 0;
    public const int INTERVAL_TICKS = 10000;
    public const float BASE_RAID_FREQ = 0.4695f;
    public const string TAG = "WRMC_Revenge";
    private int nextCheckTick = -1;
    
    public override void QuestPartTick()
    {
        base.QuestPartTick();
        if (State != QuestPartState.Enabled) return;
        
        if (nextCheckTick < 0) nextCheckTick = Find.TickManager.TicksGame + INTERVAL_TICKS;
        if (Find.TickManager.TicksGame < nextCheckTick) return;
        nextCheckTick += INTERVAL_TICKS;

        // 将freq映射到chance，freq是一个抽象的掠夺触发频率，无实际意义，只是为了在设置中体现时使得概率Chance变化近似于线性。
        // 0.4695的freq映射到chance=0.03
        float freq = (WRMegaCorpEdition.modSettings?.QPowerStruggle_RevengeFrequency ?? BASE_RAID_FREQ);
        float baseChance = 0.01f / (float) Math.Pow(1 - 0.9 * freq, 2);
        float chance = baseChance * timesWithoutAttack;
        if (Rand.Chance(chance))
        {
            WRMC_Utils.LogDebugMessage($"Calling raid at chance {chance:f3}. Times:{timesWithoutAttack}.");
            summonRaid(signalHackComplete);
            timesWithoutAttack = 0;
        }
        else
        {
            WRMC_Utils.LogDebugMessage($"Not calling raid at chance {chance:f3}. Times:{timesWithoutAttack}.");
            timesWithoutAttack += 1;
        }
    }

    public void summonRaid(string insignalEnd = null)
    {
        Map map = Find.AnyPlayerHomeMap;
        if (map == null)
        {
            WRMC_Utils.LogWarning("No Map found. Did you just abandoned your colony just for a freaking terminal?");
            return;
        }
        Faction faction = Find.FactionManager.OfMegaCorp();
        Faction.OfPlayer.TryAffectGoodwillWith(
            faction, 
            Faction.OfPlayer.GoodwillToMakeHostile(faction),
            canSendHostilityLetter: false,
            reason: WRMC_DefOfs.WRMC_Betray);
        // 比正常袭击略弱一点
        float points = StorytellerUtility.DefaultThreatPointsNow(map)
                       * new FloatRange(0.6f, 0.9f).RandomInRange
                       * (WRMegaCorpEdition.modSettings?.QPowerStruggle_RaidStrength ?? 1f);
        bool IsTerminal(Building building) => building.def == WRMC_DefOfs.WRMC_EncryptedTerminal && building.TryGetComp<Comp_EncryptedTerminal>()?.quest == this.quest;
        // terminal非空时拆terminal，terminal为空的话……应该就是普通袭击吧？
        Thing terminal = map?.listerBuildings.allBuildingsColonist.Find(IsTerminal);
        PawnsArrivalModeDef mode = new List<PawnsArrivalModeDef>()
        {
            PawnsArrivalModeDefOf.EdgeDrop,
            PawnsArrivalModeDefOf.EdgeWalkIn,
            PawnsArrivalModeDefOf.EdgeWalkInGroups
        }.RandomElement();
            
        IncidentParms parms = new IncidentParms
        {
            forced = true,
            quest = quest,
            questTag = TAG,
            target = map,
            faction = faction,
            points = points,
            raidArrivalMode = mode,
            raidStrategy = RaidStrategyDefOf.ImmediateAttack,
            attackTargets = terminal != null && terminal.Spawned
                ? new List<Thing> { terminal }
                : null,
            inSignalEnd = insignalEnd,
            letterHyperlinkThingDefs = new List<ThingDef> { WRMC_DefOfs.WRMC_EncryptedTerminal },
            customLetterLabel = "WRMC.QuestPowerStruggle.RevengeRaid.Letter".Translate(),
            customLetterText = "WRMC.QuestPowerStruggle.RevengeRaid.Text".Translate(),
        };
        
        IncidentDefOf.RaidEnemy.Worker.TryExecute(parms);
    }

    // 启动时发送信件
    protected override void Enable(SignalArgs receivedArgs)
    {
        base.Enable(receivedArgs);
        
        WRMC_Utils.LogDebugMessage("Revenge Handler Enabled");

        Faction megaCorp = Find.FactionManager.OfMegaCorp();

        var let = LetterMaker.MakeLetter(
            label: "WRMC.QuestPowerStruggle.FindOutBetrayal.Letter".Translate(megaCorp.leader.Named("LEADER")),
            text: "WRMC.QuestPowerStruggle.FindOutBetrayal.Text".Translate(megaCorp.leader.Named("LEADER"), rival.Named("ANOTHER")),
            def: LetterDefOf.NegativeEvent,
            relatedFaction: megaCorp,
            quest: quest
        );
        
        Find.LetterStack.ReceiveLetter(let, delayTicks: new IntRange(1200, 6000).RandomInRange);
        
        Faction.OfPlayer.TryAffectGoodwillWith(
            megaCorp, 
            - Faction.OfPlayer.GoodwillWith(megaCorp) - 100,
            canSendHostilityLetter: false,
            reason: WRMC_DefOfs.WRMC_Betray);
    }
    
    public override void Notify_QuestSignalReceived(Signal signal)
    {
        base.Notify_QuestSignalReceived(signal);
        
        if (State != QuestPartState.Enabled) return;
        // 收到破解完成或者终端机被毁信号后结束
        Faction faction = Find.FactionManager.OfMegaCorp();
        if (signal.tag == signalHackComplete)
        {
            var let = LetterMaker.MakeLetter(
                label: "WRMC.QuestPowerStruggle.HackedMalware.Letter".Translate(),
                text: "WRMC.QuestPowerStruggle.HackedMalware.Text".Translate(rival.Named("ANOTHER")),
                def: LetterDefOf.NeutralEvent,
                relatedFaction: faction,
                quest: quest
            );
            EndingAttack(let);
        }

        if (signal.tag == signalDestroyed)
        {
            var let = LetterMaker.MakeLetter(
                label: "WRMC.QuestPowerStruggle.TerminalDestroyed.Letter".Translate(faction.leader.Named("LEADER")),
                text: "WRMC.QuestPowerStruggle.TerminalDestroyed.Text".Translate(faction.leader.Named("LEADER"), rival.Named("ANOTHER")),
                def: LetterDefOf.NeutralEvent,
                relatedFaction: faction,
                quest: quest
            );
            EndingAttack(let);
        }
    }
    
    // 结束攻击并结束本Part。
    public void EndingAttack(ChoiceLetter letter)
    {
        Map map = Find.AnyPlayerHomeMap;
        if (map == null) 
        {
            WRMC_Utils.LogWarning("No Map Found");
            Find.LetterStack.ReceiveLetter(letter);
            return;
        }
        Faction megaCorp = Find.FactionManager.OfMegaCorp();

        bool shouldAssignNewLord(Pawn p) => p != null && p.Spawned && p.Faction == megaCorp && !p.Dead &&
                                            !p.Downed && !p.IsPrisoner && !p.IsSlave && p.GetLord()?.questTags?.Contains(TAG) == true;
        
        var pawns = map.mapPawns.AllPawns.FindAll(shouldAssignNewLord);
        foreach (var pawn in pawns)
        {
            pawn.GetLord()?.Notify_PawnLost(pawn, PawnLostCondition.ForcedByQuest);
        }
        
        if (!pawns.EnumerableNullOrEmpty())
        {
            LordMaker.MakeNewLord(megaCorp, new LordJob_ExitMapBest(LocomotionUrgency.Walk, true, true), map, pawns);
            letter.Text += "\n\n" + "WRMC.QuestPowerStruggle.RaiderLeave.ExtraText".Translate();
            Messages.Message(new Message("WRMC.QuestPowerStruggle.RaiderLeave.Message".Translate(), MessageTypeDefOf.NeutralEvent, pawns));
        }
        Find.LetterStack.ReceiveLetter(letter);
        
        Complete();
    }
    
    // 派系被毁结束
    public override void Notify_FactionRemoved(Faction faction)
    {
        if (State != QuestPartState.Enabled) return;
        if (faction == Find.FactionManager.OfMegaCorp()) Complete();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref rival, "rival");
        Scribe_Values.Look(ref nextCheckTick, "nextCheckTick", -1);
        Scribe_Values.Look(ref timesWithoutAttack, "timesWithoutAttack", 0);
        Scribe_Values.Look(ref signalDestroyed, "signalDestroyed");
        Scribe_Values.Look(ref signalHackComplete, "signalHackComplete");
        Scribe_Values.Look(ref signalTerminalSpawned, "signalTerminalSpawned");
    }
}