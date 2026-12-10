using System;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.Mono;
using HarmonyLib;
using Mortal.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LOM.SaveComments;

// 存檔欄位註解：存檔／讀檔畫面把滑鼠移到欄位上（或用鍵盤選中）按 F2 寫註解，顯示在該欄日期後面
[BepInPlugin(GUID, NAME, VERSION)]
public class Plugin : BaseUnityPlugin
{
    public const string GUID = "zseineo.mortal.savecomments";
    public const string NAME = "LOM SaveComments";
    public const string VERSION = "0.1.0";

    internal static ManualLogSource Log;
    internal static ConfigEntry<Key> EditKey;
    internal static ConfigEntry<int> MaxLength;
    internal static ConfigEntry<string> LabelFormat;

    private CommentEditor _editor;

    private void Awake()
    {
        Log = Logger;
        EditKey = Config.Bind("General", "EditKey", Key.F2, "存檔／讀檔畫面：滑鼠指著（或鍵盤選中）有存檔的欄位時，按這個鍵編輯註解");
        MaxLength = Config.Bind("General", "MaxLength", 40, new ConfigDescription("註解最多幾個字（欄位只顯示一行，太長的會被截掉）", new AcceptableValueRange<int>(1, 200)));
        LabelFormat = Config.Bind("General", "LabelFormat", "　【{0}】", "接在日期後面的顯示格式，{0} 是註解");
        _editor = new CommentEditor();
        Harmony.CreateAndPatchAll(typeof(SlotPatches), GUID);
        Logger.LogInfo($"{NAME} {VERSION} loaded, edit key = {EditKey.Value}");
    }

    private void Update()
    {
        _editor.Update();
    }

    private void OnGUI()
    {
        _editor.OnGUI();
    }
}

internal static class SlotPatches
{
    private static readonly MethodInfo GetUserFolderMethod = AccessTools.Method(typeof(SaveSystem), "GetUserFolder");

    // 遊戲的存檔資料夾（persistentDataPath/<SteamID>），和 SaveSystem.GetSaveDataFile 同一個
    internal static bool UpdateDirectory()
    {
        SaveSystem saveSystem = SaveSystem.Instance;
        if (saveSystem == null || GetUserFolderMethod == null)
        {
            return false;
        }
        string folder = (string)GetUserFolderMethod.Invoke(saveSystem, null);
        CommentStore.SetDirectory(Path.Combine(Application.persistentDataPath, folder));
        return true;
    }

    // 只有手動存檔欄位（001～100）有註解；自動存檔一直被覆蓋，不加
    internal static bool IsManualSlot(string slot)
    {
        return !string.IsNullOrEmpty(slot) && slot.All(char.IsDigit);
    }

    private static void Show(string slot, bool hasData, Text[] timeTexts)
    {
        if (!hasData || !IsManualSlot(slot) || timeTexts == null)
        {
            return;
        }
        try
        {
            if (!UpdateDirectory())
            {
                return;
            }
            string comment = CommentStore.Get(slot);
            if (comment.Length == 0)
            {
                return;
            }
            string label = string.Format(Plugin.LabelFormat.Value, comment);
            foreach (Text text in timeTexts)
            {
                if (text != null)
                {
                    text.text += label;
                }
            }
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"顯示欄位 {slot} 的註解失敗：{e.Message}");
        }
    }

    // 三種欄位的 Setup 都是重讀存檔、重寫標題與日期，接在後面補上註解
    [HarmonyPostfix]
    [HarmonyPatch(typeof(LoadSlotPanel), nameof(LoadSlotPanel.Setup))]
    private static void LoadSlotSetup(LoadSlotPanel __instance, Text[] ____timeText)
    {
        Show(__instance.Slot, __instance.HasSaveData, ____timeText);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(SaveSlotPanel), nameof(SaveSlotPanel.Setup))]
    private static void SaveSlotSetup(SaveSlotPanel __instance, string ____slot, Text[] ____timeText)
    {
        Show(____slot, __instance.HasSaveData, ____timeText);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(RecentSaveSlotPanel), nameof(RecentSaveSlotPanel.Setup))]
    private static void RecentSlotSetup(RecentSaveSlotPanel __instance, Text[] ____timeText)
    {
        Show(__instance.Slot, __instance.HasSaveData, ____timeText);
    }

    // 刪除存檔時一起刪掉註解（覆蓋存檔不刪）
    [HarmonyPostfix]
    [HarmonyPatch(typeof(SaveSystem), nameof(SaveSystem.DeleteSaveData))]
    private static void DeleteSaveData(string slot)
    {
        try
        {
            if (IsManualSlot(slot) && UpdateDirectory())
            {
                CommentStore.Remove(slot);
            }
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"刪除欄位 {slot} 的註解失敗：{e.Message}");
        }
    }
}
