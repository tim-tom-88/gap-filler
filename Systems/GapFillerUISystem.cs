using Colossal.UI.Binding;
using Game.Input;
using Game.Tools;
using Game.UI;
using Gap_Filler.Core;
using System.Linq;
using Unity.Entities;

namespace Gap_Filler.Systems
{
    public partial class GapFillerUISystem : UISystemBase
    {
        private const string UiDomain = nameof(Gap_Filler);

        private ToolSystem m_ToolSystem;
        private GapFillerToolSystem m_GapFillerToolSystem;
        private DefaultToolSystem m_DefaultToolSystem;
        private ProxyAction m_ToggleToolAction;

        private ValueBinding<bool> m_IsToolActiveBinding;
        private ValueBinding<bool> m_IsPopupVisibleBinding;
        private ValueBinding<float> m_HeightBinding;
        private ValueBinding<bool> m_CapBottomBinding;
        private ValueBinding<int> m_SelectedWallMaterialBinding;
        private ValueBinding<int> m_SelectedTopMaterialBinding;
        private ValueBinding<string> m_WallMaterialOptionsBinding;
        private ValueBinding<string> m_TopMaterialOptionsBinding;

        private readonly string[] m_WallMaterials = GapFillerMaterialCatalog.WallMaterials;
        private readonly string[] m_TopMaterials = GapFillerMaterialCatalog.TopMaterials;

        private GapFillerShapeSettings m_PopupSnapshot;
        private bool m_PopupVisible;

        protected override void OnCreate()
        {
            base.OnCreate();

            m_ToolSystem = World.GetOrCreateSystemManaged<ToolSystem>();
            m_GapFillerToolSystem = World.GetOrCreateSystemManaged<GapFillerToolSystem>();
            m_DefaultToolSystem = World.GetOrCreateSystemManaged<DefaultToolSystem>();

            m_ToggleToolAction = Mod.Settings.GetAction(nameof(Setting.ToggleTool));
            m_ToggleToolAction.shouldBeEnabled = true;

            m_IsToolActiveBinding = new ValueBinding<bool>(UiDomain, "IsGapFillerToolActive", false);
            m_IsPopupVisibleBinding = new ValueBinding<bool>(UiDomain, "IsGapFillerPopupVisible", false);
            m_HeightBinding = new ValueBinding<float>(UiDomain, "GapFillerHeightMeters", Mod.Settings?.DefaultHeightMeters ?? 8f);
            m_CapBottomBinding = new ValueBinding<bool>(UiDomain, "GapFillerCapBottom", Mod.Settings?.DefaultCapBottom ?? false);
            m_SelectedWallMaterialBinding = new ValueBinding<int>(UiDomain, "GapFillerSelectedWallMaterial", 0);
            m_SelectedTopMaterialBinding = new ValueBinding<int>(UiDomain, "GapFillerSelectedTopMaterial", 0);
            m_WallMaterialOptionsBinding = new ValueBinding<string>(UiDomain, "GapFillerWallMaterialOptionsJson", BuildOptionsJson(m_WallMaterials));
            m_TopMaterialOptionsBinding = new ValueBinding<string>(UiDomain, "GapFillerTopMaterialOptionsJson", BuildOptionsJson(m_TopMaterials));

            AddBinding(m_IsToolActiveBinding);
            AddBinding(m_IsPopupVisibleBinding);
            AddBinding(m_HeightBinding);
            AddBinding(m_CapBottomBinding);
            AddBinding(m_SelectedWallMaterialBinding);
            AddBinding(m_SelectedTopMaterialBinding);
            AddBinding(m_WallMaterialOptionsBinding);
            AddBinding(m_TopMaterialOptionsBinding);

            AddBinding(new TriggerBinding(UiDomain, "ToggleGapFillerTool", ToggleTool));
            AddBinding(new TriggerBinding<float>(UiDomain, "SetGapFillerHeightMeters", SetHeightMeters));
            AddBinding(new TriggerBinding<bool>(UiDomain, "SetGapFillerCapBottom", SetCapBottom));
            AddBinding(new TriggerBinding<int>(UiDomain, "SetGapFillerSelectedWallMaterial", SetSelectedWallMaterial));
            AddBinding(new TriggerBinding<int>(UiDomain, "SetGapFillerSelectedTopMaterial", SetSelectedTopMaterial));
            AddBinding(new TriggerBinding(UiDomain, "ApplyGapFillerSettings", ApplyPopupSettings));
            AddBinding(new TriggerBinding(UiDomain, "CancelGapFillerSettings", CancelPopupSettings));
            AddBinding(new TriggerBinding(UiDomain, "OpenGapFillerPopup", OpenPopup));
            AddBinding(new TriggerBinding(UiDomain, "CloseGapFillerPopup", ClosePopup));
            AddBinding(new TriggerBinding(UiDomain, "ForceExitGapFillerTool", ForceExitToolFromUi));
            AddBinding(new TriggerBinding(UiDomain, "EditLastGapFillerShape", EditLastShape));

            m_ToolSystem.EventToolChanged += OnToolChanged;
            SyncBindingsFromSettings(m_GapFillerToolSystem.GetCurrentSettings());
        }

        protected override void OnDestroy()
        {
            if (m_ToolSystem != null)
            {
                m_ToolSystem.EventToolChanged -= OnToolChanged;
            }

            base.OnDestroy();
        }

        protected override void OnUpdate()
        {
            if (m_ToggleToolAction != null && m_ToggleToolAction.WasPerformedThisFrame())
            {
                ToggleTool();
            }

            var isActive = m_ToolSystem != null && m_ToolSystem.activeTool is GapFillerToolSystem;
            m_IsToolActiveBinding.Update(isActive);
            m_IsPopupVisibleBinding.Update(m_PopupVisible);
            base.OnUpdate();
        }

        private void ToggleTool()
        {
            if (m_ToolSystem.activeTool is GapFillerToolSystem)
            {
                m_GapFillerToolSystem.AbortDrawing();
                m_ToolSystem.selected = Entity.Null;
                m_ToolSystem.activeTool = m_DefaultToolSystem;
                m_PopupVisible = false;
                m_IsToolActiveBinding.Update(false);
                return;
            }

            m_ToolSystem.selected = Entity.Null;
            m_ToolSystem.activeTool = m_GapFillerToolSystem;
            m_IsToolActiveBinding.Update(true);
            OpenPopup();
        }

        private void OnToolChanged(ToolBaseSystem tool)
        {
            var isActive = tool is GapFillerToolSystem;
            m_IsToolActiveBinding.Update(isActive);

            if (!isActive)
            {
                m_PopupVisible = false;
            }
        }

        private void OpenPopup()
        {
            if (m_ToolSystem.activeTool is not GapFillerToolSystem)
            {
                Mod.log.Info("Gap Filler UI: OpenPopup ignored because Gap Filler tool is not active.");
                return;
            }

            var settings = m_GapFillerToolSystem.GetCurrentSettings();
            m_PopupSnapshot = settings.Clone();
            SyncBindingsFromSettings(settings);
            m_PopupVisible = true;
            Mod.log.Info("Gap Filler UI: popup opened.");
        }

        private void ClosePopup()
        {
            m_PopupVisible = false;
            Mod.log.Info("Gap Filler UI: popup closed.");
        }

        private void ApplyPopupSettings()
        {
            var hadPendingShape = m_GapFillerToolSystem.HasPendingClosedShape();
            var placed = hadPendingShape && m_GapFillerToolSystem.ConfirmPendingShape();
            Mod.log.Info($"Gap Filler UI: apply clicked. pending={hadPendingShape}, placed={placed}");

            // Keep the popup visible if there is nothing to apply yet.
            if (!placed)
            {
                m_PopupVisible = true;
                return;
            }

            m_PopupVisible = false;
        }

        private void CancelPopupSettings()
        {
            if (m_PopupSnapshot != null)
            {
                m_GapFillerToolSystem.UpdateSettings(m_PopupSnapshot);
                SyncBindingsFromSettings(m_PopupSnapshot);
            }

            m_PopupVisible = false;
            m_GapFillerToolSystem.AbortDrawing();
            ForceExitToolFromUi();
            m_IsToolActiveBinding.Update(false);
        }

        private void ForceExitToolFromUi()
        {
            if (m_ToolSystem == null || m_DefaultToolSystem == null)
            {
                return;
            }

            m_GapFillerToolSystem.AbortDrawing();
            m_PopupVisible = false;
            m_ToolSystem.selected = Entity.Null;
            m_ToolSystem.activeTool = m_DefaultToolSystem;
            m_IsToolActiveBinding.Update(false);
            Mod.log.Info("Gap Filler UI: forced exit to default tool from UI.");
        }

        private void EditLastShape()
        {
            var edited = m_GapFillerToolSystem.EditLastPlacedShape();
            if (!edited)
            {
                return;
            }

            var settings = m_GapFillerToolSystem.GetCurrentSettings();
            SyncBindingsFromSettings(settings);
            m_PopupVisible = true;
            Mod.log.Info("Gap Filler UI: edit last shape activated.");
        }

        private void SetHeightMeters(float value)
        {
            var settings = m_GapFillerToolSystem.GetCurrentSettings();
            settings.HeightMeters = value < 0.5f ? 0.5f : value;
            m_GapFillerToolSystem.UpdateSettings(settings);
            SyncBindingsFromSettings(settings);
        }

        private void SetCapBottom(bool value)
        {
            var settings = m_GapFillerToolSystem.GetCurrentSettings();
            settings.CapBottom = value;
            m_GapFillerToolSystem.UpdateSettings(settings);
            SyncBindingsFromSettings(settings);
        }

        private void SetSelectedWallMaterial(int index)
        {
            if (index < 0 || index >= m_WallMaterials.Length)
            {
                return;
            }

            var settings = m_GapFillerToolSystem.GetCurrentSettings();
            settings.WallMaterialId = m_WallMaterials[index];
            m_GapFillerToolSystem.UpdateSettings(settings);
            SyncBindingsFromSettings(settings);
        }

        private void SetSelectedTopMaterial(int index)
        {
            if (index < 0 || index >= m_TopMaterials.Length)
            {
                return;
            }

            var settings = m_GapFillerToolSystem.GetCurrentSettings();
            settings.TopMaterialId = m_TopMaterials[index];
            m_GapFillerToolSystem.UpdateSettings(settings);
            SyncBindingsFromSettings(settings);
        }

        private void SyncBindingsFromSettings(GapFillerShapeSettings settings)
        {
            if (settings == null)
            {
                return;
            }

            m_HeightBinding.Update(settings.HeightMeters);
            m_CapBottomBinding.Update(settings.CapBottom);
            var wallIndex = System.Array.IndexOf(m_WallMaterials, settings.WallMaterialId);
            var topIndex = System.Array.IndexOf(m_TopMaterials, settings.TopMaterialId);
            m_SelectedWallMaterialBinding.Update(wallIndex < 0 ? 0 : wallIndex);
            m_SelectedTopMaterialBinding.Update(topIndex < 0 ? 0 : topIndex);
        }

        private static string BuildOptionsJson(string[] options)
        {
            if (options == null || options.Length == 0)
            {
                return "[]";
            }

            return "[" + string.Join(",", options.Select(o => $"\"{o}\"")) + "]";
        }
    }
}
