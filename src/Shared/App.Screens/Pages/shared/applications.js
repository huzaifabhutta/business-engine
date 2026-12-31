// Which applications there are, where they are, and which page belongs to which.

import * as api from "./api.js";
import { h } from "./dom.js";

// One of these opens the Back Office. A kind of business can add its own.
const forOffice = ["reports.view", "tax.manage", "items.manage", "devices.manage", "settings.change"];

const isAtCounter = site => site.isStation && api.may("sales.sell");
const preparesOnly = business => !api.may("orders.take") && ((api.may("work.prepare") && isThere("display", business)) || hasOffice(business));
const hasOffice = business => [...forOffice, ...business.permissions ?? []].some(permission => api.may(permission));

// Everybody has at least one, which then says that there is nothing to do here.
const applications = [
  { name: "pos", isFor: isAtCounter },
  { name: "staff", isFor: (site, business) => !isAtCounter(site) && !preparesOnly(business) },
  { name: "display", isFor: () => api.may("work.prepare") },
  { name: "office", isFor: (site, business) => hasOffice(business) },
];

// Every other page belongs to whoever sells, so to the Point of Sale or to the application of the staff.
const pages = { dashboard: "office", reports: "office", findings: "office", profile: "office", staff: "office", settings: "office", modules: "office", tax: "office" };

let running = { name: null, pages: new Set(), site: null, business: null };
let businesses = null;

/** What the kinds of business have for the applications, by the name of their module. */
const readBusinesses = () =>
  businesses ??= fetch("/screens/businesses.json", { cache: "no-store" }).then(answer => answer.json()).catch(() => { businesses = null; throw new api.NoConnection(); });

/** The kinds of business that can register here, with their names in English and Urdu. */
export const readKinds = async () => Object.entries(await readBusinesses()).filter(([, { program }]) => program).map(([name, { title }]) => ({ name, title }));

/** What the program for the computer of this branch is called. Only the pages over the internet know it. */
export const nameOfProgram = () => running.business.program ?? "";

async function findBusiness(site) {
  const all = await readBusinesses();
  const name = site.modules.find(module => module in all);
  if (!name) return { name: null, applications: {}, pages: {} };
  const { needs, ...business } = all[name];
  const isOn = application => !(application in needs) || site.parts.includes(needs[application]);
  return { name, ...business, applications: Object.fromEntries(Object.entries(business.applications).filter(([application]) => isOn(application))) };
}

// What a kind of business can add. Whatever it leaves out is empty.
const nothing = { pages: [], setup: [], home: "sale", refresh: async () => {}, printing: { places: () => [], changes: [] }, partGuide: { places: {}, needs: {} }, placeOf: () => null };

/** Loads what the active business adds to this application. */
export async function openBusiness(name, site) {
  const business = await findBusiness(site);
  running = { name, pages: new Set(), site, business };
  if (!(name in business.applications)) return nothing;
  if (business.hasStyle) await addStyle(`/screens/businesses/${business.name}/style.css`);
  const file = await import(`/screens/businesses/${business.name}/${name}.js`).catch(() => { throw new api.NoConnection(); });
  return { ...nothing, ...file.open(site) };
}

// Nothing is shown before it is there. Otherwise a page would jump.
const addStyle = address => new Promise((goOn, stop) => {
  if (document.querySelector(`link[href="${address}"]`)) return goOn();
  const link = h("link", { rel: "stylesheet", href: address, onload: goOn, onerror: () => { link.remove(); stop(new api.NoConnection()); } });
  document.head.append(link);
});

/** The pages that this application has itself. */
export const setPages = names => { running.pages = new Set(names); };

/** A business can have its own name for an application, which is also its address. */
const nameOf = (application, business) => business.applications[application] ?? application;

export const mayUse = (name, site, business = running.business) => site.isDisplay ? name === "display" : applications.find(a => a.name === name).isFor(site, business);

// A display is only there for what the business shows on it.
const isThere = (name, business) => name !== "display" || name in business.applications;

/** Whether the active business has this application, whoever may use it. */
export const hasApplication = name => isThere(name, running.business);

/** The applications for this person on this device. */
export const usable = () => applications
  .filter(({ name }) => mayUse(name, running.site) && hasApplication(name))
  .map(({ name }) => ({ name, isOpen: name === running.name, title: `app.${nameOf(name, running.business)}`, address: `/${nameOf(name, running.business)}` }));

const forWork = (site, business) => site.isDisplay ? "display" : applications.find(a => mayUse(a.name, site, business) && isThere(a.name, business)).name;

/** Where someone begins who only knows the address of the main computer. An old address names a page, and leads to it. */
export async function findStart(site) {
  const business = await findBusiness(site);
  const [page] = location.hash.slice(2).split("/");
  const last = api.recall("application");
  const wanted = page ? { ...pages, ...business.pages }[page] ?? forWork(site, business)
    : last ?? (api.may("settings.change") && !site.isStation ? "office" : forWork(site, business));
  const known = applications.some(a => a.name === wanted) && mayUse(wanted, site, business) && isThere(wanted, business) ? wanted : forWork(site, business);
  return `/${nameOf(known, business)}${location.hash}`;
}

const applicationOf = page => ({ ...pages, ...running.business.pages })[page] ?? forWork(running.site, running.business);

/** Whether a page can be opened on this device by this person. Over the internet, there is no other application. */
export const mayOpen = page => running.pages.has(page) || (api.onSite() && mayUse(applicationOf(page), running.site) && hasApplication(applicationOf(page)));

/** Opens a page, also if it belongs to another application. */
export function goTo(page, ...args) {
  const hash = `#/${[page, ...args].map(encodeURIComponent).join("/")}`;
  if (running.pages.has(page)) { location.hash = hash; return; }
  location.href = `/${nameOf(applicationOf(page), running.business)}${hash}`;
}
