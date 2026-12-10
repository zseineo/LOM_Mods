using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace LOM.SaveComments;

// 存檔欄位註解：存在遊戲存檔資料夾的 SaveSlotComments.ini（「欄位 = 註解」一行一筆，UTF-8）。
// 和舊的 SaveSlotExpander 同一個檔案、同一個格式，原本寫的註解直接沿用。
// 遊戲執行中用文字編輯器改檔案也會讀到（每次用到時比對修改時間）。
internal static class CommentStore
{
    public const string FileName = "SaveSlotComments.ini";

    private static readonly string[] Header =
    {
        "# 活俠傳 存檔欄位註解（LOM SaveComments）",
        "# 一行一筆：「欄位 = 註解」。可以用文字編輯器直接改，存成 UTF-8。",
        "",
    };

    private static readonly Dictionary<string, string> Comments = new Dictionary<string, string>();
    private static string _path;
    private static DateTime _loadedTime;

    // 存檔資料夾換了（換 Steam 帳號）就重新讀
    public static void SetDirectory(string directory)
    {
        string path = Path.Combine(directory, FileName);
        if (path != _path)
        {
            _path = path;
            _loadedTime = DateTime.MinValue;
            Comments.Clear();
        }
    }

    public static string Get(string slot)
    {
        Reload();
        return Comments.TryGetValue(slot, out string text) ? text : "";
    }

    // 空字串＝刪除
    public static void Set(string slot, string text)
    {
        Reload();
        text = Clean(text);
        if (text.Length == 0)
        {
            if (!Comments.Remove(slot))
            {
                return;
            }
        }
        else
        {
            Comments[slot] = text;
        }
        Write();
    }

    public static void Remove(string slot)
    {
        Set(slot, "");
    }

    private static string Clean(string text)
    {
        return (text ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
    }

    private static void Reload()
    {
        if (_path == null)
        {
            return;
        }
        DateTime time = File.Exists(_path) ? File.GetLastWriteTimeUtc(_path) : DateTime.MinValue;
        if (time == _loadedTime)
        {
            return;
        }
        _loadedTime = time;
        Comments.Clear();
        if (time == DateTime.MinValue)
        {
            return;
        }
        foreach (string line in File.ReadAllLines(_path, Encoding.UTF8))
        {
            string trimmed = line.Trim();
            int eq = trimmed.IndexOf('=');
            if (trimmed.Length == 0 || trimmed.StartsWith("#") || trimmed.StartsWith(";") || eq <= 0)
            {
                continue;
            }
            string slot = trimmed.Substring(0, eq).Trim();
            string text = Clean(trimmed.Substring(eq + 1));
            if (text.Length > 0)
            {
                Comments[slot] = text;
            }
        }
    }

    // 先寫暫存檔再換掉，寫到一半當掉不會弄壞原檔
    private static void Write()
    {
        if (_path == null)
        {
            return;
        }
        IEnumerable<string> lines = Header.Concat(Comments.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + " = " + p.Value));
        string temp = _path + ".tmp";
        File.WriteAllLines(temp, lines, new UTF8Encoding(true));
        if (File.Exists(_path))
        {
            File.Replace(temp, _path, null);
        }
        else
        {
            File.Move(temp, _path);
        }
        _loadedTime = File.GetLastWriteTimeUtc(_path);
    }
}
