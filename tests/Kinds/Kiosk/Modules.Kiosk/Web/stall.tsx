// A page that only a kiosk has. It proves that the pages of one kind are not in the program of another one.

import { openOver } from "@screens/frame/openOver";

export const openStall = (): void => openOver(close => <button type="button" className="kiosk-stall" onClick={close}>Kiosk window</button>);
