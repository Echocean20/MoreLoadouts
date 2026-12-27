using System.Collections;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("FitTest")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("ShotTest")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("MoreTest")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("MoreNet")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("SizeTest")]

namespace MoreLoadouts
{
    [BepInPlugin(Guid, "More Loadouts", "1.5.0")]
    [BepInDependency("com.nikkorap.blueprinter", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "MoreLoadouts";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> AiUsesAdded, ShowHidden, BlockTouching;

        private void Awake()
        {
            Log = Logger;
            AiUsesAdded = Config.Bind("General", "AI aircraft use added weapons", false,
                "Let computer-controlled aircraft pick from the added weapons too. In multiplayer, the server's setting counts.");
            ShowHidden = Config.Bind("Loadout menu", "Show hidden weapons", false,
                "Show the weapons you have hidden again, each with a + button to bring it back for good. Reopen the aircraft selection to see the change.");
            BlockTouching = Config.Bind("Loadout menu", "Block weapons that touch each other", true,
                "Grey out weapons that would go through one you already put on a nearby pylon. Remove that one to be able to choose them. Computer-controlled aircraft follow this too. "
                + "Combinations of the aircraft's original weapons are always allowed.");
            new Harmony(Guid).PatchAll(typeof(Plugin).Assembly);
            GameObject worker = new GameObject(Guid) { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(worker);
            worker.AddComponent<Worker>();
            Log.LogInfo("Patches applied");
        }
    }

    internal class Worker : MonoBehaviour
    {
        private IEnumerator Start()
        {
            // Other mods add their aircraft and weapons while the main menu loads. Wait until nothing has been added for a while.
            int before = -1;
            float quietSince = 0;
            while (true)
            {
                yield return new WaitForSecondsRealtime(0.5f);
                Encyclopedia all = Encyclopedia.i;
                int now = all == null || all.aircraft == null || all.weaponMounts == null || BlueprinterBusy() ? -1 : all.aircraft.Count * 10000 + all.weaponMounts.Count;
                if (now != before || now <= 0)
                {
                    before = now;
                    quietSince = Time.realtimeSinceStartup;
                }
                else if (Time.realtimeSinceStartup - quietSince > 2)
                    break;
            }
            yield return Library.Work();
        }

        private static bool BlueprinterBusy()
        {
            System.Type api = AccessTools.TypeByName("Blueprinter.Api");
            string state = api == null ? null : AccessTools.Property(api, "CurrentState")?.GetValue(null)?.ToString();
            return state != null && state != "Ready" && state != "Failed";
        }
    }
}
