import { send } from "@screens/shared/engine";
import { Module } from "./spots";

/** Every page can look different afterwards, so all of them begin again. */
export async function switchGuestOrders(isOn: boolean): Promise<void> {
  await send("SwitchModule", { module: Module, isOn });
  location.reload();
}
