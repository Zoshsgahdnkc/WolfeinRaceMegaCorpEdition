using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace WRMegaCorp;

// 加密终端机的Comp，跟踪任务的重要Comp
public class Comp_EncryptedTerminal: ThingComp
{
    public bool malwareInstalled = false;
    public Quest quest;
    public float defence = 10f;
    
    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);

        if (!respawningAfterLoad)
        {
            // QuestUtility.SendQuestTargetSignals(
            //     parent.questTags,
            //     "Installed",
            //     parent.Named("SUBJECT")
            // );
            var hackable = parent.TryGetComp<CompHackable>();
            hackable?.defence = this.defence;
        }
    }
    
    public void InstallMalware()
    {
        if (malwareInstalled) return;

        malwareInstalled = true;

        QuestUtility.SendQuestTargetSignals(
            parent.questTags,
            "MalwareInstalled",
            parent.Named("SUBJECT")
        );

        var comp = this.parent.TryGetComp<CompHackable>();
        Traverse.Create(comp).Field("progress").SetValue(0);
    }
    
    public override string CompInspectStringExtra()
    {
        if (!malwareInstalled) return base.CompInspectStringExtra();
        return "WRMC.QuestPowerStruggle.MalwareInstalledDesc".Translate();
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        if (quest == null || quest.hidden || quest.Historical || quest.dismissed)
            yield break;

        Command_Action gizmo = new Command_Action
        {
            defaultLabel = (string)"CommandOpenLinkedQuest".Translate(quest.name),
            defaultDesc = (string)"CommandOpenLinkedQuestDesc".Translate(),
            icon = TexCommand.OpenLinkedQuestTex,
            action = () =>
            {
                Find.MainTabsRoot.SetCurrentTab(MainButtonDefOf.Quests);
                ((MainTabWindow_Quests)MainButtonDefOf.Quests.TabWindow).Select(quest);
            }
        };
        yield return gizmo;
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Values.Look(ref malwareInstalled, "malwareInstalled");
        Scribe_Values.Look(ref defence, "defence");
        Scribe_References.Look(ref quest, "quest");
    }
    
}

public class CompProps_EncryptedTerminal : CompProperties
{
    public CompProps_EncryptedTerminal() => this.compClass = typeof (Comp_EncryptedTerminal);
}