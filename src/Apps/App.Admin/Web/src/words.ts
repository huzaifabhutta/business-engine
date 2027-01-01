// Only our own team reads these pages, so they are in English.

import { adaptWords, addWords, isKnown } from "@pages/shared/words.js";
import type { Action, Business, Need } from "./service";

const refusals = {
  "backup.no-key": "This branch has not sent its recovery key yet.",
  "engine.failed": "Something went wrong. Reload the page to see what was saved.",
  "licence.date-invalid": "The paid day must be within the last year or the next two years.",
  "online.invitation-ended": "This link was already used or has expired. Ask an admin for a new one.",
  "online.second-step-wrong": "The 6-digit code is incorrect. Wait for the next one and try again.",
  "password.weak": "The password needs at least 10 characters, and not the same few again and again.",
  "payment.in-future": "The payment date is in the future.",
  "permission.missing": "Only an admin can do this.",
  "phone.invalid": "Enter a phone number with 7 to 15 digits.",
  "request.too-often": "Too many attempts from this network. Try again in one hour.",
  "settings.code-invalid": "The branch code must have 1 to 10 capital letters or digits.",
  "settings.code-used": "Another branch of this business already has this branch code.",
  "request.invalid": "Something in this form cannot be used. Check the fields.",
  "settings.missing": "This business does not exist.",
  "settings.name-invalid": "Enter the names and the address. A name has up to 60 characters.",
  "sync.copy-unfinished": "The online copy of this branch is not complete, so another PC cannot continue from it.",
  "sync.unknown-site": "No PC was ever connected to this branch.",
  "staff.signed-out": "You were signed out. Sign in again.",
  "connection.in-use": "The PC of this branch already sends records. Use Replace PC.",
  "team.locked": "Too many wrong attempts. Try again in 15 minutes.",
  "team.name-used": "Someone already signs in with this name.",
  "team.sign-in-wrong": "Name, password or code is incorrect.",
  "team.unknown": "This person is no longer in the team.",
  "team.yourself": "You cannot remove yourself.",
  "update.unknown": "This version is not on the server.",
};

/** Some of these codes have words for people at a business already. Here, our team reads them. */
export function addOurWords(): void {
  const all = Object.entries(refusals).map(([code, words]) => [`refused:${code}`, [words, words]] as const);
  addWords(Object.fromEntries(all.filter(([key]) => !isKnown(key))));
  adaptWords(Object.fromEntries(all));
}

export const areas = [["PRA", "Punjab (PRA)"], ["SRB", "Sindh (SRB)"], ["KPRA", "Khyber Pakhtunkhwa (KPRA)"], ["BRA", "Balochistan (BRA)"], ["FBR", "Islamabad (FBR)"]] as const;
export const ways = [["Bank", "Bank transfer"], ["Cash", "Cash"], ["Wallet", "JazzCash or Easypaisa"], ["Cheque", "Cheque"]] as const;
export const wayText = (way: string): string => ways.find(([code]) => code === way)?.[1] ?? way;

export const many = (count: number, one: string, more = `${one}s`): string => `${count} ${count === 1 ? one : more}`;
export const rupees = (amount: number | string): string => `Rs ${Number(amount).toLocaleString("en-PK", { maximumFractionDigits: 2 })}`;

/** From 2027-01-05 to 5 January, with the year if it is not this one. */
export function day(date: string, month: "long" | "short" = "long"): string {
  const time = new Date(`${date}T00:00:00Z`);
  const year = time.getUTCFullYear() === new Date().getFullYear() ? undefined : "numeric";
  return time.toLocaleDateString("en-GB", { day: "numeric", month, year, timeZone: "UTC" });
}

/** The day of a moment, as it is here. */
export const dayOf = (time: string | Date): string => {
  const at = new Date(time);
  return [at.getFullYear(), at.getMonth() + 1, at.getDate()].map(part => String(part).padStart(2, "0")).join("-");
};

export function addDays(date: string, days: number): string {
  const time = new Date(`${date}T00:00:00Z`);
  time.setUTCDate(time.getUTCDate() + days);
  return time.toISOString().slice(0, 10);
}

/** The same day of the next month, or its last day. */
export function addMonth(date: string): string {
  const time = new Date(`${date}T00:00:00Z`);
  const wanted = time.getUTCDate();
  time.setUTCDate(1);
  time.setUTCMonth(time.getUTCMonth() + 1);
  time.setUTCDate(Math.min(wanted, new Date(Date.UTC(time.getUTCFullYear(), time.getUTCMonth() + 1, 0)).getUTCDate()));
  return time.toISOString().slice(0, 10);
}

export function ago(time: string): string {
  const minutes = Math.max(0, Math.round((Date.now() - new Date(time).getTime()) / 60_000));
  if (minutes < 1) return "just now";
  if (minutes < 60) return `${minutes} min ago`;
  if (minutes < 24 * 60) return `${many(Math.floor(minutes / 60), "hour")} ago`;
  return `${many(Math.floor(minutes / 24 / 60), "day")} ago`;
}

export const moment = (time: string): string => {
  const [then, today] = [dayOf(time), dayOf(new Date())];
  const clock = new Date(time).toLocaleTimeString("en-GB", { hour: "2-digit", minute: "2-digit" });
  return `${then === today ? "Today" : then === addDays(today, -1) ? "Yesterday" : day(then)}, ${clock}`;
};

/** How many days people can go on after the last paid day. */
const daysAfterPaid = 7;

interface Explained { title: string; explain: string; isUrgent: boolean }

const needs: Record<string, (need: Need, business: Business) => Explained> = {
  "payment.late": ({ count }, { paidUntil }) => {
    const end = addDays(paidUntil!, daysAfterPaid);
    return {
      title: `Payment is ${many(count, "day")} late`, isUrgent: true,
      explain: count > daysAfterPaid ? `No new orders since ${day(addDays(end, 1))}. Open orders and records go on.` : `New orders stop after ${day(end)}. Open orders and records go on.`,
    };
  },
  "payment.due": ({ count }, { paidUntil, isFree }) => ({
    title: count === 0 ? `${isFree ? "The free days end" : "Payment is due"} today` : `${isFree ? "Free" : "Paid"} until ${day(paidUntil!)}`, isUrgent: false, explain: "Ask for the next payment.",
  }),
  "records-damaged": () => ({ title: "The records are damaged", isUrgent: true, explain: "Call them now. Nobody may switch off the PC or delete anything." }),
  "no-backup": () => ({ title: "No backup file for 2 days", isUrgent: true, explain: "The PC makes one every night. Ask them to leave it on tonight." }),
  "not-synced": (_, { lastBackupAt }) => ({
    title: "Not heard for more than a day", isUrgent: true, explain: `${lastBackupAt ? `Last heard ${ago(lastBackupAt)}. ` : ""}Ask whether the PC is on and has internet.`,
  }),
  "low-disk-space": () => ({ title: "The disk of the PC is almost full", isUrgent: true, explain: "Less than 2 GB is free. Ask them to delete files they do not need." }),
  "records.different": ({ count }) => ({ title: `Online copy differs in ${many(count, "place")}`, isUrgent: true, explain: "The nightly comparison found this. Call them and look at the PC together." }),
  "invoices.undecided": ({ count }) => ({ title: `${many(count, "invoice")} without an answer`, isUrgent: false, explain: "A manager has to look these up at the tax authority." }),
  "program.errors": ({ count }) => ({ title: `${many(count, "error")} in the last day`, isUrgent: false, explain: "Ask them for the report from the control panel." }),
};

export function explainNeed(need: Need, business: Business): Explained {
  const known = needs[need.code]?.(need, business) ?? { title: need.code, explain: "", isUrgent: true };
  return need.site ? { ...known, title: `${need.site}: ${known.title}` } : known;
}

export const isLate = (business: Business): boolean => business.needs.some(need => need.code === "payment.late");

/** One thing to say about a business in the list. */
export function stateOf(business: Business): { words: string; look: "" | "late" | "wait" | "none" } {
  const [first] = business.needs;
  if (first) {
    const { title, isUrgent } = explainNeed(first, business);
    return { words: title, look: isUrgent ? "late" : "wait" };
  }

  if (business.sites.some(site => !site.isConnected)) return { words: business.sites.length > 1 ? "A branch has no PC yet" : "Waits for its licence key", look: "wait" };
  if (!business.paidUntil) return { words: "Not selling yet", look: "none" };
  return { words: `${business.isFree ? "Free" : "Paid"} until ${day(business.paidUntil)}`, look: "" };
}

export function actionText({ action, business, site, details }: Action): string {
  const where = [business, site !== business ? site : null].filter(Boolean).join(", ");
  switch (action) {
    case "business.added": return `Added ${business ?? details.name}`;
    case "branch.added": return `Added the branch ${where}`;
    case "contact.changed": return `Changed the contact of ${business}`;
    case "key.created": return `Created a licence key for ${where}`;
    case "computer.replacing": return `Created a licence key to replace the PC of ${where}`;
    case "payment.recorded": return `Recorded ${rupees(details.amount ?? 0)} from ${business}, paid until ${details.paidUntil ? day(details.paidUntil) : "?"}`;
    case "licence.stopped": return `Stopped the licence of ${where}`;
    case "licence.continued": return `Continued the licence of ${where}`;
    case "recovery-key.shown": return `Looked at the recovery key of ${where}`;
    case "owner.invited": return `Invited the owner of ${business}`;
    case "update.offered": return `Sent version ${details.release} to ${details.sites == null ? "all" : many(details.sites, "branch", "branches")}`;
    case "update.withdrawn": return `Withdrew version ${details.release}`;
    case "team.signed-in": return "Signed in";
    case "team.sign-in-failed": return "Entered a wrong password or code";
    case "team.joined": return "Joined the team";
    case "team.invited": return `Invited ${details.name ?? "someone"} to the team`;
    case "team.removed": return `Removed ${details.name ?? "someone"} from the team`;
    default: return action;
  }
}
