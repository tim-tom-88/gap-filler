import { bindValue, trigger } from "cs2/api";
import mod from "mod.json";

export const isToolActive$ = bindValue<boolean>(mod.id, "IsGapFillerToolActive", false);
export const isPopupVisible$ = bindValue<boolean>(mod.id, "IsGapFillerPopupVisible", false);
export const heightMeters$ = bindValue<number>(mod.id, "GapFillerHeightMeters", 8);
export const capBottom$ = bindValue<boolean>(mod.id, "GapFillerCapBottom", false);
export const selectedWallMaterial$ = bindValue<number>(mod.id, "GapFillerSelectedWallMaterial", 0);
export const selectedTopMaterial$ = bindValue<number>(mod.id, "GapFillerSelectedTopMaterial", 0);
export const wallMaterialOptionsJson$ = bindValue<string>(mod.id, "GapFillerWallMaterialOptionsJson", "[]");
export const topMaterialOptionsJson$ = bindValue<string>(mod.id, "GapFillerTopMaterialOptionsJson", "[]");

export const toggleTool = () => trigger(mod.id, "ToggleGapFillerTool");
export const openPopup = () => trigger(mod.id, "OpenGapFillerPopup");
export const closePopup = () => trigger(mod.id, "CloseGapFillerPopup");
export const applyPopup = () => trigger(mod.id, "ApplyGapFillerSettings");
export const cancelPopup = () => trigger(mod.id, "CancelGapFillerSettings");
export const forceExitTool = () => trigger(mod.id, "ForceExitGapFillerTool");
export const editLastShape = () => trigger(mod.id, "EditLastGapFillerShape");
export const setHeightMeters = (value: number) => trigger(mod.id, "SetGapFillerHeightMeters", value);
export const setCapBottom = (value: boolean) => trigger(mod.id, "SetGapFillerCapBottom", value);
export const setWallMaterial = (index: number) => trigger(mod.id, "SetGapFillerSelectedWallMaterial", index);
export const setTopMaterial = (index: number) => trigger(mod.id, "SetGapFillerSelectedTopMaterial", index);
