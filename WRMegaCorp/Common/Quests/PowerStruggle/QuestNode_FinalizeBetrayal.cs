using System;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;

namespace WRMegaCorp;

public class QuestNode_FinalizeBetrayal: QuestNode
{
    public SlateRef<String> inSignal;
    
    protected override void RunInt()
    {
        Quest quest = QuestGen.quest;
        Slate slate = QuestGen.slate;
        
        var part = new QuestPart_FinalizeBetrayal();
        part.inSignal = QuestGenUtility.HardcodedSignalWithQuestID(inSignal.GetValue(slate));
        part.another = slate.Get<Pawn>("another");
        
        quest.AddPart(part);
    }

    protected override bool TestRunInt(Slate slate) => true;
}

public class QuestPart_FinalizeBetrayal : QuestPart
{
    public string inSignal;
    public Pawn another;
    
    public override void Notify_QuestSignalReceived(Signal signal)
    {
        if (signal.tag != inSignal) return;
        // 向子任务发出结束信号，示意子任务结束
        // 此内容已经在XML中使用PassSignalToSubquest节点实现
        Quest sub = quest.GetSubquests().FirstOrDefault();
        // var signalToSend = new Signal("Quest" + sub.id + "." + inSignalRaw);
        //
        // Find.SignalManager.SendSignal(signalToSend);
        
        // 好感拉满
        Faction megaCorp = Find.FactionManager.OfMegaCorp();
        megaCorp.TryAffectGoodwillWith(Faction.OfPlayer, 200, reason:WRMC_DefOfs.WRMC_BetrayDone, canSendMessage:false);
        
        // 发送信件
        var let = LetterMaker.MakeLetter(
            "WRMC.QuestPowerStruggle.BetrayalDone.Letter".Translate(another.Named("ANOTHER")),
            "WRMC.QuestPowerStruggle.BetrayalDone.Text".Translate(
                another.Named("ANOTHER"),
                megaCorp.leader.Named("LEADER"),
                megaCorp.Named("FACTION"),
                megaCorp.LeaderTitle.Named("TITLE"),
                Faction.OfPlayer.Named("PLAYER")
                ),
            LetterDefOf.PositiveEvent,
            megaCorp,
            sub
        );
        Find.LetterStack.ReceiveLetter(let);

        // 更换新领导人
        if (!Find.WorldPawns.Contains(another)) Find.WorldPawns.PassToWorld(another, PawnDiscardDecideMode.KeepForever);
        megaCorp.leader = another;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref inSignal, "inSignal");
        Scribe_References.Look(ref another, "another");
    }
}