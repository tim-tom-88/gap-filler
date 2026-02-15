import React from "react";
import { createRoot } from "react-dom/client";
import GapFillerPopup from "../components/GapFillerPopup";
import { isPopupVisible$, isToolActive$ } from "bindings";

function PreviewApp() {
  return (
    <div
      style={{
        width: "100vw",
        height: "100vh",
        background:
          "linear-gradient(140deg, #4f7f4c 0%, #6aa063 28%, #4d824e 55%, #6e9f6b 100%)",
      }}
    >
      <div
        style={{
          position: "fixed",
          right: "16px",
          top: "16px",
          background: "rgba(0,0,0,0.55)",
          color: "#fff",
          padding: "10px 12px",
          borderRadius: "10px",
          fontFamily: "sans-serif",
          fontSize: "12px",
        }}
      >
        <div style={{ marginBottom: "6px", fontWeight: 700 }}>Gap Filler Preview</div>
        <button
          onClick={() => {
            isToolActive$.set(true);
            isPopupVisible$.set(true);
          }}
        >
          Reopen Popup
        </button>
      </div>
      <GapFillerPopup />
    </div>
  );
}

const container = document.getElementById("root");
if (!container) {
  throw new Error("Missing #root");
}

createRoot(container).render(<PreviewApp />);
