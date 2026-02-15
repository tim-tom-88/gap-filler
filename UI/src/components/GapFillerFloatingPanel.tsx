import { useEffect, useState } from "react";
import { useValue } from "cs2/api";
import {
  applyPopup,
  cancelPopup,
  capBottom$,
  closePopup,
  heightMeters$,
  isPopupVisible$,
  isToolActive$,
  selectedTopMaterial$,
  selectedWallMaterial$,
  setCapBottom,
  setHeightMeters,
  setTopMaterial,
  setWallMaterial,
} from "bindings";
import styles from "./GapFillerFloatingPanel.module.scss";

export default function GapFillerFloatingPanel() {
  const isToolActive = useValue<boolean>(isToolActive$);
  const isPopupVisible = useValue<boolean>(isPopupVisible$);
  const height = useValue<number>(heightMeters$);
  const capBottom = useValue<boolean>(capBottom$);
  const selectedWall = useValue<number>(selectedWallMaterial$);
  const selectedTop = useValue<number>(selectedTopMaterial$);

  const [localOpen, setLocalOpen] = useState(false);
  const wallMaterials = ["default_wall", "concrete_01", "brick_01"];
  const topMaterials = ["default_top", "concrete_slab", "asphalt_01"];

  useEffect(() => {
    const handler = () => setLocalOpen(true);
    window.addEventListener("gapfiller:panel-open", handler);
    return () => window.removeEventListener("gapfiller:panel-open", handler);
  }, []);

  const visible = localOpen || isToolActive || isPopupVisible;
  if (!visible) {
    return <></>;
  }

  return (
    <div className={styles.panel}>
      <div className={styles.title}>Gap Filler</div>

      <label className={styles.row}>
        <span>Height: {height.toFixed(1)} m</span>
        <input
          type="range"
          min={0.5}
          max={64}
          step={0.5}
          value={height}
          onChange={(e) => setHeightMeters(parseFloat((e.target as HTMLInputElement).value))}
        />
      </label>

      <label className={styles.row}>
        <span>Wall Material</span>
        <select value={selectedWall} onChange={(e) => setWallMaterial(parseInt((e.target as HTMLSelectElement).value, 10))}>
          {wallMaterials.map((name, index) => (
            <option key={name} value={index}>
              {name}
            </option>
          ))}
        </select>
      </label>

      <label className={styles.row}>
        <span>Top Material</span>
        <select value={selectedTop} onChange={(e) => setTopMaterial(parseInt((e.target as HTMLSelectElement).value, 10))}>
          {topMaterials.map((name, index) => (
            <option key={name} value={index}>
              {name}
            </option>
          ))}
        </select>
      </label>

      <label className={styles.checkboxRow}>
        <input type="checkbox" checked={capBottom} onChange={(e) => setCapBottom((e.target as HTMLInputElement).checked)} />
        <span>Cap Bottom</span>
      </label>

      <div className={styles.buttons}>
        <button
          className={styles.buttonSecondary}
          onClick={() => {
            cancelPopup();
            closePopup();
            setLocalOpen(false);
          }}
          type="button"
        >
          Cancel
        </button>
        <button
          className={styles.buttonPrimary}
          onClick={() => {
            applyPopup();
            closePopup();
            setLocalOpen(false);
          }}
          type="button"
        >
          Apply
        </button>
      </div>
    </div>
  );
}
