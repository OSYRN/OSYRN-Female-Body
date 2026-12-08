using System;
using System.IO;
using HarmonyLib;
using UnityEngine;
namespace Astra.FemaleOverhaul
{
    internal static class IsolatedMenu
    {
        internal static void Load(string reports)
        {
            if(!TestHarness.Active||Player.m_localPlayer!=null||FileHelpers.CloudStorageSupported)throw new InvalidOperationException("Isolated menu preconditions failed");
            var expected=Path.GetFullPath(Path.Combine(reports,"..","..","sandbox","saves"));
            if(!string.Equals(Path.GetFullPath(Utils.GetSaveDataPath(FileHelpers.FileSource.Local)),expected,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Unexpected save root");
            if(!File.Exists(Path.Combine(expected,"characters_local","astratestf.fch")))throw new InvalidOperationException("Disposable profile missing");
            World world=null;foreach(var candidate in SaveSystem.GetWorldList())if(candidate.m_name=="AstraLab"&&candidate.m_fileSource==FileHelpers.FileSource.Local)world=candidate;
            if(world==null||!Path.GetFullPath(world.GetDBPath()).StartsWith(expected+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Disposable local world missing or outside sandbox");
            var menu=UnityEngine.Object.FindFirstObjectByType<FejdStartup>();if(menu==null)throw new InvalidOperationException("No test menu");
            // Use game loading APIs without persisting selection or server-toggle preferences.
            Game.SetProfile("astratestf",FileHelpers.FileSource.Local);
            AccessTools.Field(typeof(ZNet),"m_onlineBackend").SetValue(null,AccessTools.Method(typeof(FejdStartup),"GetOnlineBackend").Invoke(menu,new object[]{false}));
            ZNet.SetServer(true,false,false,world.m_name,"",world);ZNet.ResetServerHost();
            AccessTools.Field(typeof(FejdStartup),"m_startingWorld").SetValue(menu,true);
            File.WriteAllText(Path.Combine(reports,"test-world-load.txt"),"profile=astratestf\nworld=AstraLab\nlocalOnly=True\nsaveRoot="+expected+"\npreferencesWritten=False\n");
            AccessTools.Method(typeof(FejdStartup),"TransitionToMainScene").Invoke(menu,null);
        }
    }
}
