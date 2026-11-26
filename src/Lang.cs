using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;

namespace ClawAmbilight
{
    static class Lang
    {
        public static string Preference { get; private set; } = "auto";
        public static bool IsRu { get; private set; } = DetectOsRu();
        public static CultureInfo Culture => CultureInfo.GetCultureInfo(IsRu ? "ru-RU" : "en-US");

        public static string Normalize(string? pref)
        {
            if (string.Equals(pref, "ru", StringComparison.OrdinalIgnoreCase)) return "ru";
            if (string.Equals(pref, "en", StringComparison.OrdinalIgnoreCase)) return "en";
            return "auto";
        }

        static bool DetectOsRu()
        {
            CultureInfo.CurrentUICulture.ClearCachedData();
            return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ru", StringComparison.OrdinalIgnoreCase);
        }

        public static bool Apply(ResourceDictionary? res, string? pref)
        {
            string norm = Normalize(pref);
            bool nextRu = norm == "ru" || (norm == "auto" && DetectOsRu());
            bool changed = nextRu != IsRu || norm != Preference;
            Preference = norm;
            IsRu = nextRu;
            if (res != null)
            {
                foreach (var kv in Strings)
                    res["Str_" + kv.Key] = nextRu ? kv.Value.Ru : kv.Value.En;
            }
            return changed;
        }

        public static string S(string key) =>
            Strings.TryGetValue(key, out var pair) ? (IsRu ? pair.Ru : pair.En) : key;

        public static string F(string key, params object[] args) =>
            string.Format(Culture, S(key), args);

        static readonly Dictionary<string, (string Ru, string En)> Strings = new()
        {
            ["AppTitle"] = ("Подсветка Claw", "ClawAmbilight"),
            ["TrayTip"] = ("Подсветка ClawAmbilight", "ClawAmbilight"),
            ["CloseTip"] = ("Свернуть в трей", "Minimize to tray"),
            ["SecMode"] = ("РЕЖИМ", "MODE"),
            ["ModeAmbient"] = ("Мягкий", "Soft"),
            ["ModeVibrant"] = ("Яркий", "Vibrant"),
            ["ModeStatic"] = ("Один цвет", "Static"),
            ["ModeButtons"] = ("Кнопки", "Buttons"),
            ["ModeButtonsTip"] = ("Светятся только кнопки ABXY, стики погашены", "Only ABXY buttons lit, sticks off"),
            ["SecColor"] = ("ЦВЕТ", "COLOR"),
            ["SecColors"] = ("ЦВЕТА", "COLORS"),
            ["ButtonsSub"] = ("кнопки ABXY, стики погашены", "ABXY buttons, sticks off"),
            ["LeftStickSub"] = ("левый стик", "left stick"),
            ["RightStickSub"] = ("правый стик и ABXY", "right stick and ABXY"),
            ["JoyCon"] = ("Как Joy-Con", "Joy-Con style"),
            ["JoyConTip"] = ("Неоновый синий слева, неоновый красный справа (Nintendo Switch)", "Neon blue on left, neon red on right (Nintendo Switch)"),
            ["SecFps"] = ("ЧАСТОТА ОБНОВЛЕНИЯ", "REFRESH RATE"),
            ["SecBright"] = ("ЯРКОСТЬ", "BRIGHTNESS"),
            ["BrightDisplay"] = ("Как у экрана", "Match display"),
            ["BrightManual"] = ("Вручную", "Manual"),
            ["BrightDisplayFmt"] = ("до {0:0}% экрана", "up to {0:0}% display"),
            ["SecSat"] = ("НАСЫЩЕННОСТЬ (МЯГКИЙ РЕЖИМ)", "SATURATION (SOFT MODE)"),
            ["SecSmooth"] = ("СКОРОСТЬ РЕАКЦИИ", "RESPONSE SPEED"),
            ["SmoothSlow"] = ("плавно", "smooth"),
            ["SmoothMid"] = ("средне", "medium"),
            ["SmoothInstant"] = ("мгновенно", "instant"),
            ["SecBat"] = ("НА БАТАРЕЕ", "ON BATTERY"),
            ["BatNormal"] = ("Как от сети", "Same as AC"),
            ["BatEco"] = ("Экономно", "Eco"),
            ["BatOff"] = ("Выключать", "Turn off"),
            ["Autostart"] = ("Запускать вместе с Windows", "Start with Windows"),
            ["LangLabel"] = ("Язык", "Language"),
            ["LangAuto"] = ("Авто", "Auto"),
            ["QuitBtn"] = ("Выйти и погасить", "Quit and turn off"),
            ["HideBtn"] = ("Свернуть в трей", "Minimize to tray"),

            ["TrayToggle"] = ("Подсветка включена", "Lighting enabled"),
            ["TraySettings"] = ("Настройки", "Settings"),
            ["TrayExit"] = ("Выход", "Exit"),

            ["StOff"] = ("Выключено", "Off"),
            ["StLocked"] = ("Пауза: экран заблокирован", "Paused: screen locked"),
            ["StScreenOff"] = ("Пауза: экран погашен", "Paused: display off"),
            ["StBatOff"] = ("Выключено на батарее", "Off on battery"),
            ["StBatEco"] = ("Экономно на батарее", "Eco on battery"),
            ["StNoCap"] = ("Захват экрана недоступен, повтор...", "Screen capture unavailable, retrying..."),
            ["StNoLed"] = ("Контроллер подсветки не найден", "LED controller not found")
        };
    }
}
