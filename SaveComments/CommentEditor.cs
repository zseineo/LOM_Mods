using System;
using System.Collections.Generic;
using HarmonyLib;
using Mortal.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace LOM.SaveComments;

// 編輯註解的小視窗（IMGUI；中文輸入法可用）。開著時暫停遊戲輸入，打字不會動到後面的存檔畫面
internal sealed class CommentEditor
{
    private static readonly string[] FontNames =
    {
        "Microsoft JhengHei UI", "Microsoft JhengHei", "Microsoft YaHei UI", "Microsoft YaHei", "PMingLiU", "SimSun", "Arial"
    };

    private static readonly AccessTools.FieldRef<SaveSlotPanel, string> SaveSlotName = AccessTools.FieldRefAccess<SaveSlotPanel, string>("_slot");

    private const string FieldName = "LOM.SaveComments.Field";

    private readonly InputBlocker _blocker = new InputBlocker();
    private bool _open;
    private string _slot;
    private string _text;
    private bool _focusField;
    private string _toast;
    private float _toastUntil;

    private bool _stylesReady;
    private GUIStyle _dim;
    private GUIStyle _window;
    private GUIStyle _label;
    private GUIStyle _field;
    private GUIStyle _button;
    private GUIStyle _toastStyle;

    public void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }
        if (_open)
        {
            // 輸入法選字中按 Esc 是取消選字，不關視窗
            if ((keyboard.escapeKey.wasPressedThisFrame && string.IsNullOrEmpty(Input.compositionString)) || keyboard[Plugin.EditKey.Value].wasPressedThisFrame)
            {
                Close();
            }
            return;
        }
        if (keyboard[Plugin.EditKey.Value].wasPressedThisFrame)
        {
            TryOpen();
        }
    }

    private void TryOpen()
    {
        if (!FindSlot(out string slot, out bool hasData))
        {
            return; // 不在存檔／讀檔畫面：不理會
        }
        if (!hasData || !SlotPatches.IsManualSlot(slot))
        {
            ShowToast("這一欄沒有存檔，不能寫註解。");
            return;
        }
        if (!SlotPatches.UpdateDirectory())
        {
            ShowToast("找不到存檔資料夾。");
            return;
        }
        _slot = slot;
        _text = CommentStore.Get(slot);
        _focusField = true;
        _open = true;
        _blocker.Block();
    }

    private void Commit()
    {
        try
        {
            CommentStore.Set(_slot, _text);
            RefreshSlots(_slot);
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"儲存欄位 {_slot} 的註解失敗：{e}");
            ShowToast("儲存註解失敗，詳見 BepInEx 記錄。");
        }
        Close();
    }

    private void Close()
    {
        _open = false;
        _blocker.Restore();
    }

    private void ShowToast(string text)
    {
        _toast = text;
        _toastUntil = Time.unscaledTime + 2.5f;
    }

    // 只重畫同一欄（讀檔畫面的「最近存檔」也可能是這一欄）；全部重畫要重讀 100 個存檔
    private static void RefreshSlots(string slot)
    {
        foreach (LoadSlotPanel panel in UnityEngine.Object.FindObjectsOfType<LoadSlotPanel>())
        {
            if (panel.Slot == slot)
            {
                panel.Setup();
            }
        }
        foreach (SaveSlotPanel panel in UnityEngine.Object.FindObjectsOfType<SaveSlotPanel>())
        {
            if (SaveSlotName(panel) == slot)
            {
                panel.Setup();
            }
        }
        foreach (RecentSaveSlotPanel panel in UnityEngine.Object.FindObjectsOfType<RecentSaveSlotPanel>())
        {
            if (panel.Slot == slot)
            {
                panel.Setup();
            }
        }
    }

    // 先看滑鼠指著的欄位，沒有再看鍵盤／手把選中的
    private static bool FindSlot(out string slot, out bool hasData)
    {
        if (FromObject(Hovered(), out slot, out hasData))
        {
            return true;
        }
        EventSystem eventSystem = EventSystem.current;
        return FromObject(eventSystem != null ? eventSystem.currentSelectedGameObject : null, out slot, out hasData);
    }

    private static GameObject Hovered()
    {
        EventSystem eventSystem = EventSystem.current;
        Mouse mouse = Mouse.current;
        if (eventSystem == null || mouse == null)
        {
            return null;
        }
        PointerEventData pointer = new PointerEventData(eventSystem) { position = mouse.position.ReadValue() };
        List<RaycastResult> hits = new List<RaycastResult>();
        eventSystem.RaycastAll(pointer, hits);
        // 只看最上層：確認視窗等擋在前面時不算指著欄位
        return hits.Count > 0 ? hits[0].gameObject : null;
    }

    private static bool FromObject(GameObject target, out string slot, out bool hasData)
    {
        slot = null;
        hasData = false;
        if (target == null)
        {
            return false;
        }
        LoadSlotPanel load = target.GetComponentInParent<LoadSlotPanel>();
        if (load != null)
        {
            slot = load.Slot;
            hasData = load.HasSaveData;
            return true;
        }
        SaveSlotPanel save = target.GetComponentInParent<SaveSlotPanel>();
        if (save != null)
        {
            slot = SaveSlotName(save);
            hasData = save.HasSaveData;
            return true;
        }
        RecentSaveSlotPanel recent = target.GetComponentInParent<RecentSaveSlotPanel>();
        if (recent != null)
        {
            slot = recent.Slot;
            hasData = recent.HasSaveData;
            return true;
        }
        return false;
    }

    public void OnGUI()
    {
        if (!_open && (_toast == null || Time.unscaledTime > _toastUntil))
        {
            return;
        }
        EnsureStyles();
        GUI.depth = -1000;
        if (!_open)
        {
            Vector2 size = _toastStyle.CalcSize(new GUIContent(_toast));
            GUI.Label(new Rect((Screen.width - size.x) / 2f, Screen.height * 0.12f, size.x, size.y), _toast, _toastStyle);
            return;
        }
        GUI.Box(new Rect(0, 0, Screen.width, Screen.height), GUIContent.none, _dim);
        float width = Mathf.Min(760f, Screen.width - 40f);
        Rect rect = new Rect((Screen.width - width) / 2f, Screen.height * 0.35f, width, 210f);
        GUI.ModalWindow(0x5C0333, rect, DrawWindow, "存檔 " + _slot + " 的註解", _window);
    }

    private void DrawWindow(int id)
    {
        Event e = Event.current;
        if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && string.IsNullOrEmpty(Input.compositionString))
        {
            e.Use();
            Commit();
            return;
        }
        GUILayout.Label("Enter 確定、Esc 取消；清空後確定＝刪除註解", _label);
        GUI.SetNextControlName(FieldName);
        _text = GUILayout.TextField(_text ?? "", Plugin.MaxLength.Value, _field);
        if (_focusField)
        {
            GUI.FocusControl(FieldName);
            _focusField = false;
        }
        GUILayout.Space(10f);
        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("確定", _button, GUILayout.Width(120f)))
        {
            Commit();
        }
        if (GUILayout.Button("取消", _button, GUILayout.Width(120f)))
        {
            Close();
        }
        GUILayout.EndHorizontal();
    }

    private void EnsureStyles()
    {
        if (_stylesReady)
        {
            return;
        }
        Font font = Font.CreateDynamicFontFromOSFont(FontNames, 20);
        _dim = new GUIStyle { normal = { background = SolidTexture(new Color(0f, 0f, 0f, 0.55f)) } };
        _window = new GUIStyle(GUI.skin.window) { font = font, fontSize = 22, padding = new RectOffset(18, 18, 40, 16) };
        Texture2D windowBackground = SolidTexture(new Color(0.09f, 0.09f, 0.11f, 0.97f));
        _window.normal.background = windowBackground;
        _window.onNormal.background = windowBackground;
        _window.normal.textColor = Color.white;
        _window.onNormal.textColor = Color.white;
        _label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 18, wordWrap = true };
        _label.normal.textColor = new Color(0.8f, 0.8f, 0.8f);
        _field = new GUIStyle(GUI.skin.textField) { font = font, fontSize = 22, fixedHeight = 40f, alignment = TextAnchor.MiddleLeft };
        _button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 18, fixedHeight = 36f };
        _toastStyle = new GUIStyle(GUI.skin.box) { font = font, fontSize = 20, padding = new RectOffset(16, 16, 10, 10) };
        _toastStyle.normal.background = SolidTexture(new Color(0.09f, 0.09f, 0.11f, 0.9f));
        _toastStyle.normal.textColor = Color.white;
        _stylesReady = true;
    }

    private static Texture2D SolidTexture(Color color)
    {
        Texture2D texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }
}

// 暫停遊戲輸入（所有已啟用的 InputAction 與 EventSystem），關視窗時恢復；同時光機
internal sealed class InputBlocker
{
    private List<InputAction> _disabledActions;
    private EventSystem _eventSystem;
    private bool _eventSystemWasEnabled;
    private bool _blocking;

    public void Block()
    {
        if (_blocking)
        {
            return;
        }
        _blocking = true;
        _disabledActions = new List<InputAction>();
        foreach (InputAction action in InputSystem.ListEnabledActions())
        {
            action.Disable();
            _disabledActions.Add(action);
        }
        _eventSystem = EventSystem.current;
        if (_eventSystem != null)
        {
            _eventSystemWasEnabled = _eventSystem.enabled;
            _eventSystem.enabled = false;
        }
    }

    public void Restore()
    {
        if (!_blocking)
        {
            return;
        }
        _blocking = false;
        foreach (InputAction action in _disabledActions)
        {
            try
            {
                action.Enable();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"無法恢復輸入 {action?.name}：{e.Message}");
            }
        }
        _disabledActions = null;
        if (_eventSystem != null)
        {
            _eventSystem.enabled = _eventSystemWasEnabled;
        }
        _eventSystem = null;
    }
}
