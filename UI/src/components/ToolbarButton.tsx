import classNames from "classnames";
import { useValue } from "cs2/api";
import { Button, Tooltip } from "cs2/ui";
import {
  isToolActive$,
  toggleTool,
} from "bindings";
import styles from "./ToolbarButton.module.scss";
import icon from "images/gapfiller.svg";

export default function ToolbarButton() {
  const isActive = useValue<boolean>(isToolActive$);

  return (
    <div className={styles.root}>
      <Tooltip tooltip="Gap Filler">
        <Button
          variant="floating"
          className={classNames(styles.toggle, isActive && styles.selected)}
          onSelect={toggleTool}
        >
          <img
            src={icon}
            alt="Gap Filler"
            style={{
              width: "16px",
              height: "16px",
              maxWidth: "100%",
              maxHeight: "100%",
              objectFit: "contain",
              pointerEvents: "none",
            }}
          />
        </Button>
      </Tooltip>
    </div>
  );
}
