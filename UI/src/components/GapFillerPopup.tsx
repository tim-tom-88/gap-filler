import { useValue } from "cs2/api";
import { useState } from "react";
import {
  applyPopup,
  cancelPopup,
  capBottom$,
  closePopup,
  forceExitTool,
  editLastShape,
  heightMeters$,
  isToolActive$,
  isPopupVisible$,
  selectedTopMaterial$,
  selectedWallMaterial$,
  setCapBottom,
  setHeightMeters,
  setTopMaterial,
  setWallMaterial,
  topMaterialOptionsJson$,
  wallMaterialOptionsJson$,
} from "bindings";

export default function GapFillerPopup() {
  const isPopupVisible = Boolean(useValue<boolean>(isPopupVisible$));
  const isToolActive = Boolean(useValue<boolean>(isToolActive$));
  const visible = isPopupVisible || isToolActive;
  const height = Number(useValue<number>(heightMeters$) ?? 8);
  const capBottom = Boolean(useValue<boolean>(capBottom$));
  const parseOptions = (raw: string | null | undefined, fallback: string[]) => {
    if (!raw) return fallback;
    try {
      const parsed = JSON.parse(raw);
      if (Array.isArray(parsed) && parsed.every((x) => typeof x === "string")) {
        return parsed as string[];
      }
    } catch {
      // use fallback
    }
    return fallback;
  };
  const wallMaterials = parseOptions(useValue<string>(wallMaterialOptionsJson$), ["default_wall", "concrete_01", "brick_01"]);
  const topMaterials = parseOptions(useValue<string>(topMaterialOptionsJson$), ["default_top", "concrete_slab", "asphalt_01"]);
  const selectedWall = Number(useValue<number>(selectedWallMaterial$) ?? 0);
  const selectedTop = Number(useValue<number>(selectedTopMaterial$) ?? 0);
  const [openMenu, setOpenMenu] = useState<"wall" | "top" | null>(null);

  if (!visible) {
    return <></>;
  }

  const safeWall = Math.max(0, Math.min(wallMaterials.length - 1, selectedWall));
  const safeTop = Math.max(0, Math.min(topMaterials.length - 1, selectedTop));
  const decreaseHeight = () => setHeightMeters(Math.max(0.5, Math.round((height - 0.5) * 2) / 2));
  const increaseHeight = () => setHeightMeters(Math.min(64, Math.round((height + 0.5) * 2) / 2));
  const activateByKey = (action: () => void) => (e: React.KeyboardEvent<HTMLElement>) => {
    if (e.key === "Enter" || e.key === " ") {
      e.preventDefault();
      action();
    }
  };
  const lineStyle: React.CSSProperties = {
    marginTop: "10px",
    color: "#e2ebf5",
    fontSize: "13px",
    lineHeight: 1,
    whiteSpace: "nowrap",
  };
  const labelStyle: React.CSSProperties = {
    display: "inline-block",
    width: "64px",
    fontWeight: 700,
    color: "#d7e2ef",
  };
  const miniButtonStyle: React.CSSProperties = {
    display: "inline-block",
    boxSizing: "border-box",
    minWidth: "30px",
    height: "28px",
    padding: "6px 10px",
    borderRadius: "7px",
    border: "1px solid #7f97b1",
    background: "#36506a",
    color: "#ffffff",
    cursor: "pointer",
    fontSize: "13px",
    fontWeight: 700,
    userSelect: "none",
    lineHeight: 1,
    textAlign: "center",
    verticalAlign: "middle",
  };
  const valueTagStyle: React.CSSProperties = {
    display: "inline-block",
    minWidth: "114px",
    height: "28px",
    padding: "6px 10px",
    margin: "0 8px",
    borderRadius: "7px",
    border: "1px solid #4d5c6d",
    background: "#1f2a36",
    color: "#eef3fa",
    fontSize: "12px",
    fontWeight: 700,
    textAlign: "center",
    verticalAlign: "middle",
    boxSizing: "border-box",
  };
  const pickerStyle: React.CSSProperties = {
    ...valueTagStyle,
    width: "214px",
    margin: "0 0 0 8px",
    textAlign: "left",
    background: "#1f2a36",
    color: "#eef3fa",
    outline: "none",
    cursor: "pointer",
  };
  const menuStyle: React.CSSProperties = {
    position: "absolute",
    top: "32px",
    left: "72px",
    width: "214px",
    maxHeight: "180px",
    overflowY: "auto",
    borderRadius: "8px",
    border: "1px solid #6f849c",
    background: "#1a2430",
    boxShadow: "0 10px 24px rgba(0,0,0,0.55)",
    zIndex: 20,
  };
  const menuItemStyle: React.CSSProperties = {
    padding: "8px 10px",
    fontSize: "12px",
    color: "#eef3fa",
    cursor: "pointer",
    borderBottom: "1px solid rgba(255,255,255,0.06)",
  };
  const actionBarStyle: React.CSSProperties = {
    marginTop: "14px",
    display: "flex",
    justifyContent: "flex-end",
    gap: "8px",
  };
  const actionButtonBase: React.CSSProperties = {
    boxSizing: "border-box",
    display: "inline-flex",
    alignItems: "center",
    justifyContent: "center",
    minWidth: "78px",
    height: "32px",
    padding: "0 12px",
    borderRadius: "7px",
    border: "1px solid #6f849c",
    color: "#fff",
    cursor: "pointer",
    fontSize: "12px",
    fontWeight: 700,
    lineHeight: 1,
    userSelect: "none",
  };
  const cancelButtonStyle: React.CSSProperties = {
    ...actionButtonBase,
    background: "#4d5b68",
  };
  const applyButtonStyle: React.CSSProperties = {
    ...actionButtonBase,
    background: "#2f80ed",
    border: "1px solid #75aaf0",
  };

  return (
    <div
      style={{
        position: "fixed",
        top: "170px",
        left: "18px",
        zIndex: 2147483647,
        pointerEvents: "none",
      }}
    >
      <div
        style={{
          width: "376px",
          padding: "14px",
          borderRadius: "12px",
          border: "1px solid rgba(196, 216, 238, 0.35)",
          background: "rgba(14, 20, 28, 0.96)",
          boxShadow: "0 16px 30px rgba(0,0,0,0.52)",
          color: "#ffffff",
          pointerEvents: "auto",
        }}
      >
        <div style={{ fontSize: "28px", fontWeight: 800, marginBottom: "4px" }}>Gap Filler</div>

        <div style={lineStyle}>
          <span style={labelStyle}>Height:</span>
          <span role="button" tabIndex={0} style={miniButtonStyle} onClick={decreaseHeight} onKeyDown={activateByKey(decreaseHeight)}>-</span>
          <span style={valueTagStyle}>{height.toFixed(1)}m</span>
          <span role="button" tabIndex={0} style={miniButtonStyle} onClick={increaseHeight} onKeyDown={activateByKey(increaseHeight)}>+</span>
        </div>

        <div style={{ ...lineStyle, position: "relative" }}>
          <span style={labelStyle}>Wall:</span>
          <span
            role="button"
            tabIndex={0}
            style={pickerStyle}
            onClick={() => setOpenMenu(openMenu === "wall" ? null : "wall")}
            onKeyDown={activateByKey(() => setOpenMenu(openMenu === "wall" ? null : "wall"))}
          >
            {wallMaterials[safeWall]} {openMenu === "wall" ? "▲" : "▼"}
          </span>
          {openMenu === "wall" && (
            <div style={menuStyle}>
              {wallMaterials.map((id, index) => (
                <div
                  key={id}
                  style={{ ...menuItemStyle, background: index === safeWall ? "rgba(79,145,233,0.35)" : "transparent" }}
                  onClick={() => {
                    setWallMaterial(index);
                    setOpenMenu(null);
                  }}
                >
                  {id}
                </div>
              ))}
            </div>
          )}
        </div>

        <div style={{ ...lineStyle, position: "relative" }}>
          <span style={labelStyle}>Top:</span>
          <span
            role="button"
            tabIndex={0}
            style={pickerStyle}
            onClick={() => setOpenMenu(openMenu === "top" ? null : "top")}
            onKeyDown={activateByKey(() => setOpenMenu(openMenu === "top" ? null : "top"))}
          >
            {topMaterials[safeTop]} {openMenu === "top" ? "▲" : "▼"}
          </span>
          {openMenu === "top" && (
            <div style={menuStyle}>
              {topMaterials.map((id, index) => (
                <div
                  key={id}
                  style={{ ...menuItemStyle, background: index === safeTop ? "rgba(79,145,233,0.35)" : "transparent" }}
                  onClick={() => {
                    setTopMaterial(index);
                    setOpenMenu(null);
                  }}
                >
                  {id}
                </div>
              ))}
            </div>
          )}
        </div>

        <div style={lineStyle}>
          <span style={labelStyle}>Bottom:</span>
          <span style={valueTagStyle}>{capBottom ? "On" : "Off"}</span>
          <span
            role="button"
            tabIndex={0}
            style={{ ...miniButtonStyle, minWidth: "80px", marginLeft: "8px" }}
            onClick={() => setCapBottom(!capBottom)}
            onKeyDown={activateByKey(() => setCapBottom(!capBottom))}
          >
            {capBottom ? "Disable" : "Enable"}
          </span>
        </div>

        <div style={actionBarStyle}>
          <span
            role="button"
            tabIndex={0}
            style={{ ...cancelButtonStyle, marginRight: "auto" }}
            onClick={() => editLastShape()}
            onKeyDown={activateByKey(() => editLastShape())}
          >
            Edit Last
          </span>
          <span
            role="button"
            tabIndex={0}
            style={cancelButtonStyle}
            onClick={() => {
              cancelPopup();
              closePopup();
              forceExitTool();
            }}
            onKeyDown={activateByKey(() => {
              cancelPopup();
              closePopup();
              forceExitTool();
            })}
          >
            Cancel
          </span>
          <span
            role="button"
            tabIndex={0}
            style={applyButtonStyle}
            onClick={() => {
              applyPopup();
              closePopup();
            }}
            onKeyDown={activateByKey(() => {
              applyPopup();
              closePopup();
            })}
          >
            Apply
          </span>
        </div>
      </div>
    </div>
  );
}
