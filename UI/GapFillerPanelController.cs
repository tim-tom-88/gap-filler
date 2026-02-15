using Gap_Filler.Core;
using System;
using System.Collections.Generic;

namespace Gap_Filler.UI
{
    public interface IGapFillerPanelAdapter
    {
        // NOTE: Replace with verified CS2 UI binding API and dropdown data providers.
        void SetVisible(bool visible);
        void BindHeight(float value, float min, float max, float step);
        void BindWallMaterialOptions(IReadOnlyList<string> materialIds, string selected);
        void BindTopMaterialOptions(IReadOnlyList<string> materialIds, string selected);
        void BindBottomMaterialOptions(IReadOnlyList<string> materialIds, string selected);
        void BindCapBottom(bool capBottom);

        event Action<float> HeightChanged;
        event Action<string> WallMaterialChanged;
        event Action<string> TopMaterialChanged;
        event Action<string> BottomMaterialChanged;
        event Action<bool> CapBottomChanged;

        event Action ApplyClicked;
        event Action CancelClicked;
        event Action EditLastShapeClicked;
    }

    public interface IGapFillerMaterialCatalog
    {
        // NOTE: Bind this to game material/template query systems once API names are verified.
        IReadOnlyList<string> GetWallMaterialIds();
        IReadOnlyList<string> GetTopMaterialIds();
        IReadOnlyList<string> GetBottomMaterialIds();
    }

    public sealed class GapFillerPanelController
    {
        private readonly IGapFillerPanelAdapter m_Panel;
        private readonly IGapFillerMaterialCatalog m_Catalog;

        private GapFillerShapeSettings m_Draft;

        public GapFillerPanelController(IGapFillerPanelAdapter panel, IGapFillerMaterialCatalog catalog)
        {
            m_Panel = panel;
            m_Catalog = catalog;

            m_Draft = new GapFillerShapeSettings();
            WireEvents();
        }

        public event Action<GapFillerShapeSettings> DraftChanged;
        public event Action<GapFillerShapeSettings> ApplyRequested;
        public event Action CancelRequested;
        public event Action EditLastRequested;

        public GapFillerShapeSettings Draft => m_Draft;

        public void Show(GapFillerShapeSettings current)
        {
            m_Draft = current?.Clone() ?? new GapFillerShapeSettings();

            m_Panel.BindHeight(m_Draft.HeightMeters, min: 0.5f, max: 256f, step: 0.5f);
            m_Panel.BindCapBottom(m_Draft.CapBottom);
            m_Panel.BindWallMaterialOptions(m_Catalog.GetWallMaterialIds(), m_Draft.WallMaterialId);
            m_Panel.BindTopMaterialOptions(m_Catalog.GetTopMaterialIds(), m_Draft.TopMaterialId);
            m_Panel.BindBottomMaterialOptions(m_Catalog.GetBottomMaterialIds(), m_Draft.BottomMaterialId);
            m_Panel.SetVisible(true);
        }

        public void Hide()
        {
            m_Panel.SetVisible(false);
        }

        private void WireEvents()
        {
            m_Panel.HeightChanged += value =>
            {
                m_Draft.HeightMeters = value;
                DraftChanged?.Invoke(m_Draft.Clone());
            };

            m_Panel.WallMaterialChanged += id =>
            {
                m_Draft.WallMaterialId = id;
                DraftChanged?.Invoke(m_Draft.Clone());
            };

            m_Panel.TopMaterialChanged += id =>
            {
                m_Draft.TopMaterialId = id;
                DraftChanged?.Invoke(m_Draft.Clone());
            };

            m_Panel.BottomMaterialChanged += id =>
            {
                m_Draft.BottomMaterialId = id;
                DraftChanged?.Invoke(m_Draft.Clone());
            };

            m_Panel.CapBottomChanged += enabled =>
            {
                m_Draft.CapBottom = enabled;
                DraftChanged?.Invoke(m_Draft.Clone());
            };

            m_Panel.ApplyClicked += () => ApplyRequested?.Invoke(m_Draft.Clone());
            m_Panel.CancelClicked += () => CancelRequested?.Invoke();
            m_Panel.EditLastShapeClicked += () => EditLastRequested?.Invoke();
        }
    }
}
