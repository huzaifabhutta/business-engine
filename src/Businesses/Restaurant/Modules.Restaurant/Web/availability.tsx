// What cannot be ordered at the moment. It opens over any page, also over one that is not made with React.

import { openOver } from "@screens/frame/openOver";
import { AvailabilitySheet } from "./availability/AvailabilitySheet";

export const openAvailability = (): void => openOver(close => <AvailabilitySheet onClose={close} />);
