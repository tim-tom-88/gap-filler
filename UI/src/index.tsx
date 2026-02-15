import { ModRegistrar } from "cs2/modding";
import ToolbarButton from "components/ToolbarButton";
import GapFillerPopup from "components/GapFillerPopup";

const register: ModRegistrar = (moduleRegistry) => {
  moduleRegistry.append("GameTopLeft", ToolbarButton);
  moduleRegistry.append("Game", GapFillerPopup);
};

export default register;
