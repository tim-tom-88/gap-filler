import { createBinding } from "cs2/api";

export const isToolActive$ = createBinding<boolean>(true);
export const isPopupVisible$ = createBinding<boolean>(true);
export const heightMeters$ = createBinding<number>(8);
export const capBottom$ = createBinding<boolean>(false);
export const selectedWallMaterial$ = createBinding<number>(0);
export const selectedTopMaterial$ = createBinding<number>(0);

export const applyPopup = () => {
  // eslint-disable-next-line no-console
  console.log("Preview Apply", {
    height: heightMeters$.get(),
    capBottom: capBottom$.get(),
    wall: selectedWallMaterial$.get(),
    top: selectedTopMaterial$.get(),
  });
};

export const cancelPopup = () => {
  isPopupVisible$.set(false);
};

export const closePopup = () => {
  isPopupVisible$.set(false);
};

export const forceExitTool = () => {
  isToolActive$.set(false);
  isPopupVisible$.set(false);
};

export const setHeightMeters = (value: number) => {
  heightMeters$.set(value);
};

export const setCapBottom = (value: boolean) => {
  capBottom$.set(value);
};

export const setWallMaterial = (index: number) => {
  selectedWallMaterial$.set(index);
};

export const setTopMaterial = (index: number) => {
  selectedTopMaterial$.set(index);
};
