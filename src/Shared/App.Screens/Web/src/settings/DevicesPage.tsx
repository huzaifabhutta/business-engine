// Devices, how others connect, and printers.

import { useState } from "react";
import { hasApplication } from "../../../Pages/shared/applications.js";
import { type Answer, ask, deviceId, send } from "../shared/engine";
import { ActionButton, Field, Form, SendButton } from "../shared/Form";
import { Sheet } from "../shared/Sheet";
import { shortCode } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { t } from "../shared/words";
import { Printers, type Printing } from "./Printers";

type Device = Answer<"ListDevices">[number];
type Sharing = Answer<"ReadSharing">;
type Open = { what: "approve" | "block"; device: Device };

const order = { Waiting: 0, Approved: 1, Blocked: 2 };

// Whoever switches it off on a tablet would lock themselves out, so the button is only on the main computer.
const isMainComputer = ["127.0.0.1", "localhost", "[::1]"].includes(location.hostname);

/** "printing" says what gets its work on paper in this kind of business. */
export function DevicesPage({ printing }: { printing: Printing }) {
  const [known, readAgain] = useAnswer(async () => {
    const [devices, sharing] = await Promise.all([ask("ListDevices"), ask("ReadSharing")]);
    return { sharing, devices: devices.sort((a, b) => order[a.state] - order[b.state] || a.name.localeCompare(b.name)) };
  }, 5000);
  const [open, setOpen] = useState<Open | null>(null);
  const close = () => setOpen(null);
  return (
    <>
      <section>
        <h1>{t("devices")}</h1>
        <div className="sharing">{known && <Address sharing={known.sharing} whenChanged={readAgain} />}</div>
        <div className="rows">
          {known?.devices.map(device => (
            <DeviceRow key={device.deviceId} device={device} onApprove={() => setOpen({ what: "approve", device })} onBlock={() => setOpen({ what: "block", device })} />
          ))}
        </div>
      </section>
      <Printers printing={printing} />
      {open?.what === "approve" && <ApproveSheet device={open.device} onClose={close} whenChanged={readAgain} />}
      {open?.what === "block" && <BlockSheet device={open.device} onClose={close} whenChanged={readAgain} />}
    </>
  );
}

function Address({ sharing: { isOn, canChange, address, fingerprint }, whenChanged }: { sharing: Sharing; whenChanged: () => Promise<void> }) {
  const change = async () => {
    await send("ShareOverNetwork", { isOn: !isOn });

    // It opens a moment later, on a slow computer after a few.
    for (let i = 0; i < 20; i++) {
      await new Promise(done => setTimeout(done, 250));
      const now = await ask("ReadSharing");
      if (now.isOn !== isOn && Boolean(now.address) === now.isOn) break;
    }
    await whenChanged();
  };
  return (
    <>
      <p className="hint">{address ? <>{t("devices.connect")} <strong dir="ltr">{address}</strong></> : t(isOn ? "sharing.no-network" : "devices.only-here")}</p>
      {fingerprint && <p className="hint">{t("devices.compare")} <strong dir="ltr">{fingerprint}</strong></p>}
      {isMainComputer && canChange && <ActionButton run={change}>{t(isOn ? "sharing.stop" : "sharing.start")}</ActionButton>}
      {isMainComputer && canChange && !isOn && <p className="hint">{t("sharing.explain")}</p>}
    </>
  );
}

function DeviceRow({ device, onApprove, onBlock }: { device: Device; onApprove: () => void; onBlock: () => void }) {
  const isThis = device.deviceId === deviceId();
  return (
    <div className={`row ${device.state.toLowerCase()}`}>
      <div>
        <strong>{device.name}</strong><span className="code">{shortCode(device.deviceId)}</span>
        <small>{isThis ? t("devices.this") : t(`devices.${device.state}`)}{device.use === "Display" && ` · ${t("devices.use-Display")}`}{device.stationCode && ` · ${t("devices.station")}: ${device.stationCode}`}</small>
      </div>
      {device.state === "Waiting" && <button type="button" className="main" onClick={onApprove}>{t("devices.approve")}</button>}
      {device.state !== "Blocked" && !isThis && <button type="button" onClick={onBlock}>{t("devices.block")}</button>}
    </div>
  );
}

interface DeviceSheetProps {
  device: Device;
  onClose: () => void;
  whenChanged: () => Promise<void>;
}

function ApproveSheet({ device, onClose, whenChanged }: DeviceSheetProps) {
  const [use, setUse] = useState<Device["use"]>("Staff");
  return (
    <Sheet title={`${device.name}, ${shortCode(device.deviceId)}`} onClose={onClose}>
      <Form onSend={async values => {
        await send("ApproveDevice", { deviceId: device.deviceId, stationCode: (use === "Staff" && values.text("station").toUpperCase()) || null, use });
        onClose();
        await whenChanged();
      }}>
        {hasApplication("display") && (
          <Field label={t("devices.use")} hint={t("devices.use-hint")}>
            <select value={use} onChange={event => setUse(event.target.value as Device["use"])}>
              <option value="Staff">{t("devices.use-Staff")}</option><option value="Display">{t("devices.use-Display")}</option>
            </select>
          </Field>
        )}
        {use === "Staff" && <Field label={t("devices.station")} hint={t("devices.station-hint")}><input name="station" maxLength={10} autoComplete="off" dir="ltr" /></Field>}
        <SendButton>{t("devices.approve")}</SendButton>
      </Form>
    </Sheet>
  );
}

function BlockSheet({ device, onClose, whenChanged }: DeviceSheetProps) {
  return (
    <Sheet title={`${t("devices.block")}: ${device.name}`} onClose={onClose}>
      <Form onSend={async values => {
        await send("BlockDevice", { deviceId: device.deviceId, reason: values.text("reason") });
        onClose();
        await whenChanged();
      }}>
        <Field label={t("devices.reason")}><input name="reason" required maxLength={200} /></Field>
        <SendButton className="danger">{t("devices.block")}</SendButton>
      </Form>
    </Sheet>
  );
}
