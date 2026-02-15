using Colossal;
using Colossal.IO.AssetDatabase;
using Game.Input;
using Game.Modding;
using Game.Settings;
using System.Collections.Generic;

namespace Gap_Filler
{
    [FileLocation(nameof(Gap_Filler))]
    [SettingsUIGroupOrder(kGeneralGroup)]
    [SettingsUIShowGroupName(kGeneralGroup)]
    public class Setting : ModSetting
    {
        public const string kSection = "Main";
        public const string kGeneralGroup = "General";

        public Setting(IMod mod) : base(mod) { }

        [SettingsUISection(kSection, kGeneralGroup)]
        [SettingsUISlider(min = 1f, max = 32f, step = 0.5f, scalarMultiplier = 1f)]
        public float DefaultHeightMeters { get; set; } = 8f;

        [SettingsUISection(kSection, kGeneralGroup)]
        [SettingsUISlider(min = 0.5f, max = 10f, step = 0.25f, scalarMultiplier = 1f)]
        public float CloseLoopSnapRadiusMeters { get; set; } = 2f;

        [SettingsUISection(kSection, kGeneralGroup)]
        public bool DefaultCapBottom { get; set; } = false;

        [SettingsUISection(kSection, kGeneralGroup)]
        [SettingsUIKeyboardBinding]
        public ProxyBinding ToggleTool { get; set; }

        public override void SetDefaults()
        {
            DefaultHeightMeters = 8f;
            CloseLoopSnapRadiusMeters = 2f;
            DefaultCapBottom = false;
        }
    }

    public class LocaleEN : IDictionarySource
    {
        private readonly Setting m_Setting;

        public LocaleEN(Setting setting)
        {
            m_Setting = setting;
        }

        public IEnumerable<KeyValuePair<string, string>> ReadEntries(IList<IDictionaryEntryError> errors, Dictionary<string, int> indexCounts)
        {
            return new Dictionary<string, string>
            {
                { m_Setting.GetSettingsLocaleID(), "Gap Filler" },
                { m_Setting.GetOptionTabLocaleID(Setting.kSection), "Main" },
                { m_Setting.GetOptionGroupLocaleID(Setting.kGeneralGroup), "General" },

                { m_Setting.GetOptionLabelLocaleID(nameof(Setting.DefaultHeightMeters)), "Default Height (m)" },
                { m_Setting.GetOptionDescLocaleID(nameof(Setting.DefaultHeightMeters)), "Starting extrusion height for new gap-filler shapes." },

                { m_Setting.GetOptionLabelLocaleID(nameof(Setting.CloseLoopSnapRadiusMeters)), "Close Snap Radius (m)" },
                { m_Setting.GetOptionDescLocaleID(nameof(Setting.CloseLoopSnapRadiusMeters)), "Distance to first point required to snap/close the polygon." },

                { m_Setting.GetOptionLabelLocaleID(nameof(Setting.DefaultCapBottom)), "Cap Bottom By Default" },
                { m_Setting.GetOptionDescLocaleID(nameof(Setting.DefaultCapBottom)), "If enabled, new shapes include a bottom cap." },

                { m_Setting.GetOptionLabelLocaleID(nameof(Setting.ToggleTool)), "Toggle Gap Filler Tool" },
                { m_Setting.GetOptionDescLocaleID(nameof(Setting.ToggleTool)), "Keyboard shortcut to activate/deactivate the Gap Filler tool." },
            };
        }

        public void Unload() { }
    }
}
