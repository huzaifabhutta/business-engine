// What these pages ask the service for. Somebody is signed in by a cookie that no script can read.

import { NoConnection } from "@pages/shared/api.js";

export type Role = "Support" | "Admin";
export interface Person { name: string; role: Role }
export interface Need { code: string; site: string | null; count: number }
export interface SiteRow { siteId: string; name: string; isConnected: boolean; version: string | null }
export interface Business {
  businessId: string; name: string; ownerName: string | null; phone: string | null; sites: SiteRow[]; paidUntil: string | null; isFree: boolean;
  lastBackupAt: string | null; needs: Need[];
}
export interface Branch {
  siteId: string; name: string; address: string; isConnected: boolean; hasRecords: boolean; keyEndsAt: string | null; version: string | null;
  lastBackupAt: string | null; isStopped: boolean; errors: number; waitingInvoices: number; hasRecoveryKey: boolean;
}
export interface Payment { amount: string; way: string; paidOn: string; paidUntil: string; note: string; recordedBy: string }
export interface BusinessPage { business: Business; sites: Branch[]; payments: Payment[]; hasOwnerJoined: boolean }
export interface Key { businessId: string; siteId: string; key: string; endsAt: string }
export interface RecoveryKey { key: string; since: string }
export interface Update { release: string; program: string; version: string; toEveryone: boolean; sites: string[] }
export interface Member { memberId: string; name: string; signInName: string; role: Role; hasJoined: boolean }
export interface Action { who: string; action: string; business: string | null; site: string | null; details: { amount?: number; paidUntil?: string; release?: string; sites?: number | null; name?: string }; doneAt: string }

interface OneBusiness { businessId: string }
interface OneSite extends OneBusiness { siteId: string }
type Nothing = Record<string, never>;

interface Doors {
  SignIn: [{ name: string; password: string; secondStep: string }, Nothing];
  ReadInvitation: [{ code: string }, { name: string; signInName: string; secret: string }];
  Join: [{ code: string; password: string; secondStep: string }, Nothing];
  SignOut: [Nothing, Nothing];
  ReadMe: [Nothing, Person];
  ListBusinesses: [Nothing, Business[]];
  ReadBusiness: [OneBusiness, BusinessPage];
  ReplaceComputer: [OneSite, Key];
  AddBusiness: [{ businessName: string; siteName: string; siteCode: string; address: string; area: string; ownerName: string; phone: string; language: string }, Key];
  AddBranch: [OneBusiness & { siteName: string; siteCode: string; address: string; area: string }, Key];
  CreateKey: [OneSite, Key];
  ChangeContact: [OneBusiness & { ownerName: string; phone: string }, Nothing];
  RecordPayment: [OneBusiness & { paymentId: string; amount: string; way: string; paidOn: string; paidUntil: string; note: string }, Nothing];
  StopLicence: [OneSite & { isStopped: boolean }, Nothing];
  ShowRecoveryKeys: [OneSite, RecoveryKey[]];
  InviteOwner: [OneBusiness, { link: string; endsAt: string }];
  ListUpdates: [Nothing, Update[]];
  OfferUpdate: [{ release: string; toEveryone: boolean; sites: string[] }, Nothing];
  WithdrawUpdate: [{ release: string }, Nothing];
  ListTeam: [Nothing, Member[]];
  ListActions: [Nothing, Action[]];
  AddMember: [{ name: string; signInName: string; role: Role }, { link: string }];
  InviteMember: [{ memberId: string }, { link: string }];
  RemoveMember: [{ memberId: string }, Nothing];
}

/** What the service did not do, and why. */
export class Refusal extends Error {
  readonly code: string;

  constructor(code: string, message: string) {
    super(message);
    this.code = code;
  }
}

let whenSignedOut = () => {};

/** Says what happens when the sign-in ended. */
export const onSignedOut = (run: () => void): void => { whenSignedOut = run; };

export async function ask<Name extends keyof Doors>(name: Name, ...[question]: Doors[Name][0] extends Nothing ? [] : [Doors[Name][0]]): Promise<Doors[Name][1]> {
  const answer = await fetch(`/v1/${name}`, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(question ?? {}) })
    .catch(() => { throw new NoConnection(); });
  const body = await answer.json().catch(() => { throw new NoConnection(); });
  if (answer.ok) return body;
  if (answer.status === 401 && name !== "ReadMe") whenSignedOut();
  throw new Refusal(body.code, body.message);
}
