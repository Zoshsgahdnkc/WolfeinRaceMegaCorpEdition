using System.Linq;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace WRMegaCorp;

public class QuestNode_PassSignalToSubquest: QuestNode
{
    public SlateRef<string> inSignal;
    public SlateRef<string> outSignal;
    
    protected override void RunInt()
    {
    
        Quest quest = QuestGen.quest;
        Slate slate = QuestGen.slate;
        
        var part = new QuestPart_PassSignalToSubquest();
        part.insignal = QuestGenUtility.HardcodedSignalWithQuestID(inSignal.GetValue(slate));
        part.outsignal = outSignal.GetValue(slate);
        
        quest.AddPart(part);
    }

    protected override bool TestRunInt(Slate slate) => true;
}

public class QuestPart_PassSignalToSubquest : QuestPart
{
    public string insignal;
    public string outsignal;
    
    public override void Notify_QuestSignalReceived(Signal signal)
    {
        base.Notify_QuestSignalReceived(signal);
        if (signal.tag != insignal) return;

        var sub = quest.GetSubquests().FirstOrDefault();
        if (sub == null) return;
        
        var signalToSend = new Signal("Quest" + sub.id + "." + outsignal);
        Find.SignalManager.SendSignal(signalToSend);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref insignal, "insignal");
        Scribe_Values.Look(ref outsignal, "outsignal");
    }
}