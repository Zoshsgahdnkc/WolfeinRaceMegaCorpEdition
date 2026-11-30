using System;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace WRMegaCorp;

public class QuestNode_PowerStruggle: QuestNode
{
    public static readonly float ThreatMul = 1f;
    public static readonly float BaseReward1 = 3000;
    public static readonly float Reward2Mul = 1.7f;
    public static readonly float BaseReward2 = 12000;
    
    protected override void RunInt()
    {
        var slate = QuestGen.slate;
        var quest = QuestGen.quest;
        Map map;
        if (!slate.TryGet<Map>("map", out map))
        {
            map = QuestGen_Get.GetMap();
            slate.Set("map", map);
        }

        var ticks = GenDate.TicksPerDay * (WRMegaCorpEdition.modSettings?.QPowerStruggle_TotalDays ?? 30);
        slate.Set("TimeoutTicks", ticks);
        slate.Set<int>("TimeoutDays", ticks / GenDate.TicksPerDay);
        
        // set threat and reward value
        var threatPointStoryteller = StorytellerUtility.DefaultThreatPointsNow(map);
        var threatPoint = threatPointStoryteller * ThreatMul * (WRMegaCorpEdition.modSettings?.QPowerStruggle_RaidStrength ?? 1f);
        var reward = (threatPoint + BaseReward1) * (float)Math.Sqrt(WRMegaCorpEdition.modSettings?.QPowerStruggle_RewardMul ?? 1f);
        var reward2 = (threatPoint * Reward2Mul + BaseReward2) * (WRMegaCorpEdition.modSettings?.QPowerStruggle_RewardMul ?? 1f);
        slate.Set("points", threatPoint);
        slate.Set("rewardValue", reward);
        
        var faction = Find.FactionManager.OfMegaCorp();
        // 确保对手和主管不会重名
        Pawn another;
        do
        {
            another = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                PawnKindDef.Named("Wolfein_MegaCorpRegionalSupervisor"),
                faction
            ));
        }
        while (another.LabelShort == faction.leader.LabelShort);
        
        // set desc text
        slate.Set("faction", faction);
        slate.Set("title", faction.LeaderTitle);
        slate.Set("leader", faction.leader);
        slate.Set("another", another);
        slate.Set("rebelID", Find.FactionManager.OfResistance().GetUniqueLoadID());
        
        // set terminal
        var terminal = ThingMaker.MakeThing(WRMC_DefOfs.WRMC_EncryptedTerminal);
        var hackable = terminal.TryGetComp<CompHackable>();
        var comp = terminal.TryGetComp<Comp_EncryptedTerminal>();
        // hackablecomp的defence会在postspawnsetup中被覆盖，所以设置一个特殊的defence覆盖回去。
        comp.defence = (float)Math.Floor((threatPoint * 25 + 150000) / 100) * 100 * (WRMegaCorpEdition.modSettings?.QPowerStruggle_HackingDifficultyMul ?? 1f);
        comp.quest = quest;
        terminal.SetFaction(Faction.OfPlayer);
        
        // 调试消息
        WRMC_Utils.LogDebugMessage($"Power Struggle POINTS VIEW:\nthreat:{threatPoint}\nrew1:{reward}, rew2:{reward2}\ndefence:{comp.defence / 60}");
        
        slate.Set("terminal", terminal);
        string signalHacked = QuestGenUtility.HardcodedSignalWithQuestID("terminal.Hacked");
        string signalStarted = QuestGenUtility.HardcodedSignalWithQuestID("terminal.HackingStarted");
        string signalThreshold = QuestGenUtility.HardcodedSignalWithQuestID("terminal.ReachHackingThreshold");
        string signalDestroyed = QuestGenUtility.HardcodedSignalWithQuestID("terminal.Destroyed");
        string signalMalwareInstalled = QuestGenUtility.HardcodedSignalWithQuestID("terminal.MalwareInstalled");
        string signalSpawned = QuestGenUtility.HardcodedSignalWithQuestID("terminal.Spawned");
        
        // hackable.hackingStartedSignal = signalStarted;
        // hackable.hackingCompletedSignal = signalHacked;
        
        // 投放空降仓
        quest.DropPods(map.Parent, Gen.YieldSingle(terminal.MakeMinified()), useTradeDropSpot:true);

        // 设置跟踪终端信息的part
        var trackingTerminal = new QuestPart_TrackingTerminal();
        trackingTerminal.terminal = terminal;
        trackingTerminal.inSignalEnable = signalStarted;
        // 触发子任务的信号
        trackingTerminal.reachThresholdSignal = signalThreshold;
        quest.AddPart(trackingTerminal);
        
        // 设置反叛处理的part
        var revengeHandler = new QuestPart_RevengeHandler();
        revengeHandler.rival = another;
        revengeHandler.inSignalEnable = signalMalwareInstalled;
        revengeHandler.signalHackComplete = signalHacked;
        revengeHandler.signalDestroyed = signalDestroyed;
        revengeHandler.signalTerminalSpawned = signalSpawned;
        quest.AddPart(revengeHandler);
        
        // 设置子任务，在受到指定信号后触发
        QuestPart_AddBetrayalQuest subQuestPart = new QuestPart_AddBetrayalQuest();
        subQuestPart.quest = quest;
        subQuestPart.inSignal = signalThreshold;
        subQuestPart.terminal = terminal;
        subQuestPart.leader = faction.leader;
        subQuestPart.title = faction.LeaderTitle;
        subQuestPart.another = another;
        subQuestPart.faction = faction;
        subQuestPart.rewardValue = reward2;
        subQuestPart.map = map;
        subQuestPart.timeoutTicks = ticks;
        quest.AddPart(subQuestPart);

    }

    protected override bool TestRunInt(Slate slate)
    {
        bool researchFinished = ResearchProjectDefOf.MicroelectronicsBasics.IsFinished;
        var faction = Find.FactionManager.OfMegaCorp();
        bool megaCorpNonHostile =
            faction != null && !faction.defeated && !faction.HostileTo(Faction.OfPlayer);
        return researchFinished && megaCorpNonHostile;
    }
}

// 用于在收到信号时检测并转发
public class QuestNode_Filter_TerminalSignal: QuestNode_Filter
{
    public SlateRef<string> inSignal;
    public SlateRef<string> outSignalClean;
    public SlateRef<string> outSignalMalware;
    public SlateRef<Thing> terminal;
    protected override QuestPart_Filter MakeFilterQuestPart()
    {
        var slate = QuestGen.slate;
        var part = new QuestPart_Filter_TerminalSignal()
        {
            inSignal = inSignal.GetValue(slate),
            outSignal = QuestGenUtility.HardcodedSignalWithQuestID(outSignalClean.GetValue(slate)),
            outSignalElse = QuestGenUtility.HardcodedSignalWithQuestID(outSignalMalware.GetValue(slate)),
            terminal = terminal.GetValue(slate)
        };
        return part;
    }
}

public class QuestPart_Filter_TerminalSignal : QuestPart_Filter
{
    public Thing terminal;
    protected override bool Pass(SignalArgs args)
    {
        var comp = terminal?.TryGetComp<Comp_EncryptedTerminal>();
        return comp != null && !comp.malwareInstalled;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref terminal, "terminal");
    }
}

public class QuestPart_AddBetrayalQuest: QuestPartCanDisable
{
    public string inSignal;
    public Thing terminal;
    public Pawn leader;
    public String title;
    public Pawn another;
    public Faction faction;
    public Map map;
    public float rewardValue;
    public int timeoutTicks;
    
    protected override void ProcessQuestSignal(Signal signal)
    {
        if (signal.tag != this.inSignal) return;

        Slate slate = QuestGen.slate;
        Slate s = new Slate();
        s.Set("terminal", terminal);
        s.Set("leader", leader);
        s.Set("title", title);
        s.Set("another", another);
        s.Set("faction", faction);
        s.Set("map", map);
        s.Set("rewardValue", rewardValue);
        
        // 计算任务的剩余时间，让两个任务同时过期
        int remainingTimeoutTicks = timeoutTicks - (Find.TickManager.TicksGame - quest.acceptanceTick);
        if (remainingTimeoutTicks < GenDate.TicksPerHour) remainingTimeoutTicks = GenDate.TicksPerHour;
        s.Set("TimeoutTicks", remainingTimeoutTicks);
        
        Quest q = QuestUtility.GenerateQuestAndMakeAvailable(WRMC_DefOfs.WRMC_PowerStruggle_Subscript, s);
        q.parent = quest;
        
        QuestUtility.SendLetterQuestAvailable(q);
        
        Disable();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref inSignal, "inSignal");
        Scribe_References.Look(ref terminal, "terminal");
        Scribe_References.Look(ref leader, "leader");
        Scribe_Values.Look(ref title, "title");
        Scribe_References.Look(ref another, "another");
        Scribe_References.Look(ref faction, "faction");
        Scribe_References.Look(ref map, "map");
        Scribe_Values.Look(ref rewardValue, "rewardValue");
        Scribe_Values.Look(ref timeoutTicks, "timeoutTicks");
    }
}

public class QuestPart_FailNotYetAcceptedSubquest : QuestPart
{
    public string inSignal;
    public override void Notify_QuestSignalReceived(Signal signal)
    {
        base.Notify_QuestSignalReceived(signal);
        if (signal.tag != this.inSignal) return;

        WRMC_Utils.LogDebugMessage("Cleaning...");
        var subs = quest.GetSubquests();
        if (subs.EnumerableNullOrEmpty()) return;
        foreach (var sub in subs)
        {
            if (sub.State == QuestState.NotYetAccepted)
            {
                //子任务静默失败
                sub.End(QuestEndOutcome.Fail, sendLetter: false, playSound: false);
            }
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref inSignal, "inSignal");
    }
}
    
public class QuestNode_FailNotYetAcceptedSubquest: QuestNode
{
    public SlateRef<string> inSignal;
        
    protected override void RunInt()
    {
        Quest quest = QuestGen.quest;
        Slate slate = QuestGen.slate;
        
        var part = new QuestPart_FailNotYetAcceptedSubquest();
        part.inSignal = QuestGenUtility.HardcodedSignalWithQuestID(inSignal.GetValue(slate));
        quest.AddPart(part);
    }

    protected override bool TestRunInt(Slate slate) => true;
}