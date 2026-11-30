using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace WRMegaCorp;

// 和芯片有关的数个Comp，负责处理插入芯片相关
public class Comp_TargetableTerminal: CompTargetable
{
    protected override TargetingParameters GetTargetingParameters()
    {
        return new TargetingParameters()
        {
            canTargetBuildings = true,
            validator = isTerminal
        };
    }

    public override IEnumerable<Thing> GetTargets(Thing targetChosenByPlayer = null)
    {
        yield return targetChosenByPlayer;
    }

    private bool isTerminal(TargetInfo target)
    {
        Thing thing = target.Thing;
        if (thing?.def != WRMC_DefOfs.WRMC_EncryptedTerminal) return false;
        return !thing.TryGetComp<Comp_EncryptedTerminal>().malwareInstalled;
    }

    protected override bool PlayerChoosesTarget => true;

    public override string CompInspectStringExtra()
    {
        return "WRMC.MalwareChip.InspectString".Translate();
    }
}

public class CompTargetEffect_InstallMalware : CompTargetEffect
{
    public override void DoEffectOn(Pawn user, Thing target)
    {
        if (!user.IsColonistPlayerControlled) return;
        if (target?.def != WRMC_DefOfs.WRMC_EncryptedTerminal) return;
        var comp = target.TryGetComp<Comp_EncryptedTerminal>();
        if (comp.malwareInstalled) return;
        
        Job job = JobMaker.MakeJob(WRMC_DefOfs.WRMC_InstallMalware, (LocalTargetInfo) target, (LocalTargetInfo) (Thing) this.parent);
        job.count = 1;
        job.playerForced = true;
        user.jobs.TryTakeOrderedJob(job);
    }
}

public class JobDriver_InstallMalware : JobDriver
{
  private const TargetIndex TerminalInd = TargetIndex.A;
  private const TargetIndex ChipInd = TargetIndex.B;
  private const int DurationTicks = 600;
  private 
  #nullable disable
  Mote warmupMote;

  private Thing Terminal => this.job.GetTarget(TargetIndex.A).Thing;

  private Thing Chip => this.job.GetTarget(TargetIndex.B).Thing;

  public override bool TryMakePreToilReservations(bool errorOnFailed)
  {
    return this.pawn.Reserve(Terminal, this.job, errorOnFailed: errorOnFailed) && this.pawn.Reserve((LocalTargetInfo) this.Chip, this.job, errorOnFailed: errorOnFailed);
  }

  protected override IEnumerable<Toil> MakeNewToils()
  {
    yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.Touch).FailOnDespawnedOrNull<Toil>(TargetIndex.B).FailOnDespawnedOrNull<Toil>(TargetIndex.A);
    yield return Toils_Haul.StartCarryThing(TargetIndex.B);
    yield return Toils_Goto.GotoBuild(TargetIndex.A).FailOnDespawnedOrNull<Toil>(TargetIndex.A);
    Toil toil = Toils_General.Wait(600);
    toil.WithProgressBarToilDelay(TargetIndex.A);
    toil.FailOnDespawnedOrNull<Toil>(TargetIndex.A);
    toil.FailOnCannotTouch<Toil>(TargetIndex.A, PathEndMode.Touch);
    yield return toil;
    yield return Toils_General.Do(Install);
  }

  private void Install()
  {
      var comp = Terminal?.TryGetComp<Comp_EncryptedTerminal>();
      if (comp == null)
      {
          WRMC_Utils.LogError($"Cannot find Comp_EncryptedTerminal to Install. Terminal: {Terminal}");
          return;
      }
      comp.InstallMalware();
      Pawn leader = Find.FactionManager.OfMegaCorp().leader;
      var let = LetterMaker.MakeLetter(
          "WRMC.QuestPowerStruggle.Installed.Letter".Translate(),
          "WRMC.QuestPowerStruggle.Installed.Desc".Translate(pawn.Named("PAWN"), leader.Named("LEADER")),
          LetterDefOf.NegativeEvent,
          Terminal,
          quest: comp.quest);
      Find.LetterStack.ReceiveLetter(let);
      Chip.SplitOff(1).Destroy();
  }
}
