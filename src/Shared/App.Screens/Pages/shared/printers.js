// Where the receipts of this device come out.

import * as api from "./api.js";

let latest = null;

/** The newest list is remembered, so that a receipt does not have to wait for it. */
export const readPrinters = () => (latest = api.ask("ReadPrinters"));

/** Where the receipts of this device come out by themselves, or undefined if its browser has to print them. */
export async function ownPrinter() {
  const { stations } = await (latest ?? readPrinters()).catch(() => readPrinters());
  return stations.find(s => s.deviceId === api.device().deviceId);
}

/** Another person or another language begins. */
export const forgetPrinters = () => { latest = null; };
