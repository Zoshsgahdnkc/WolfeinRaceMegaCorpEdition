using RimWorld;
using Verse;

namespace WRMegaCorp;

// 跟踪当前黑入进度并发出信号。
public class QuestPart_TrackingTerminal: QuestPartActivable
{
    public Thing terminal;
    // 没有序列化，但也不需要序列化。每次载入后都置0重新发送信号。没有下游接收信号的话无伤大雅。
    public int terminalThresholdSignalSentTimes;
    public float threshold = 0.05f;
    public string reachThresholdSignal;
    public const int intervalTicks = 400;
    
    private int nextCheckTick = -1;

    public override void QuestPartTick()
    {
        if (nextCheckTick < 0)
            nextCheckTick = Find.TickManager.TicksGame + intervalTicks;

        if (Find.TickManager.TicksGame < nextCheckTick)
            return;

        nextCheckTick += intervalTicks;

        CompHackable hack = terminal?.TryGetComp<CompHackable>();

        if (terminalThresholdSignalSentTimes < 3 && hack != null && hack.ProgressPercent >= threshold)
        {
            Find.SignalManager.SendSignal(new Signal(reachThresholdSignal));
            terminalThresholdSignalSentTimes += 1;
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref terminal, "terminal");
        Scribe_Values.Look(ref threshold, "threshold", 0.05f);
        Scribe_Values.Look(ref reachThresholdSignal, "reachThresholdSignal");
        Scribe_Values.Look(ref nextCheckTick, "nextCheckTick", -1);
    }
}