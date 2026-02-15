using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Game;
using Game.Modding;
using Game.SceneFlow;
using Gap_Filler.Systems;
using System.IO;

namespace Gap_Filler
{
    public class Mod : IMod
    {
        public static ILog log = LogManager.GetLogger($"{nameof(Gap_Filler)}.{nameof(Mod)}").SetShowsErrorsInUI(false);
        public static Setting Settings { get; private set; }
        public static string ModPath { get; private set; }

        private Setting m_Setting;

        public void OnLoad(UpdateSystem updateSystem)
        {
            log.Info(nameof(OnLoad));

            if (GameManager.instance.modManager.TryGetExecutableAsset(this, out var asset))
            {
                log.Info($"Current mod asset at {asset.path}");
                ModPath = Path.GetDirectoryName(asset.path);
                log.Info($"Gap Filler mod directory: {ModPath}");
            }

            m_Setting = new Setting(this);
            Settings = m_Setting;
            m_Setting.RegisterKeyBindings();
            m_Setting.RegisterInOptionsUI();
            GameManager.instance.localizationManager.AddSource("en-US", new LocaleEN(m_Setting));

            AssetDatabase.global.LoadSettings(nameof(Gap_Filler), m_Setting, new Setting(this));

            updateSystem.UpdateAt<GapFillerToolSystem>(SystemUpdatePhase.ToolUpdate);
            updateSystem.UpdateAt<GapFillerUISystem>(SystemUpdatePhase.UIUpdate);
        }

        public void OnDispose()
        {
            log.Info(nameof(OnDispose));
            if (m_Setting != null)
            {
                m_Setting.UnregisterInOptionsUI();
                m_Setting = null;
            }

            Settings = null;
            ModPath = null;
        }
    }
}
