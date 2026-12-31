// Makes the React pages: types from the description of the API, the type check, then a few files that a browser can read.
// The usual build calls it: node build.mjs TARGET-FOLDER FOLDER-OF-A-KIND… Without a kind, all of them are made.

import { spawnSync } from "node:child_process";
import { copyFileSync, existsSync, globSync, mkdirSync, readFileSync, statSync, utimesSync, writeFileSync } from "node:fs";
import { basename, dirname, join, relative, resolve, sep } from "node:path";
import { fileURLToPath } from "node:url";
import { describe } from "./describe.mjs";

const web = dirname(fileURLToPath(import.meta.url));
const pages = resolve(web, "../Pages");
const all = resolve(web, "../../../Businesses");
const kinds = process.argv.length > 3 ? process.argv.slice(3).map(folder => resolve(folder)) : globSync("*/Edition.props", { cwd: all }).map(file => join(all, dirname(file)));

// A kind of business can have React pages of its own, in a folder "Web" beside its other pages. Its module has the name of its folder.
const businesses = kinds.flatMap(kind => globSync("*/Web", { cwd: kind }).map(folder => ({ name: basename(kind).toLowerCase(), web: join(kind, folder), pages: resolve(kind, folder, "../Pages") })));

// Modules that any kind of business can have, such as Modules.SelfOrdering.
const features = globSync("Modules.*", { cwd: resolve(web, "../../../Features") }).map(folder => folder.slice("Modules.".length).toLowerCase());
const target = resolve(process.argv[2] ?? join(web, "../../../../artifacts/web/try"));

const [major, minor] = process.versions.node.split(".").map(Number);
if (!(major >= 24 || (major === 22 && minor >= 12))) stop(`Node.js ${process.versions.node} is too old. Install version 24 or later from https://nodejs.org`);

installPackages();
describeApi();
run("The React pages have type errors.", process.execPath, [join(web, "node_modules/typescript/bin/tsc"), "--project", web, "--pretty", "false"]);
await makeFiles();

function stop(message) {
  // MSBuild shows a line like this as an error of its own.
  console.error(`build.mjs : error REACT : ${message}`);
  process.exit(1);
}

function run(problem, command, args, options = {}) {
  const { status, error } = spawnSync(command, args, { cwd: web, stdio: "inherit", ...options });
  if (status !== 0) stop(error ? `${problem} ${error.message}` : problem);
}

// Exactly the versions of package-lock.json, and only when they changed. Packages may not run anything while they are installed.
function installPackages() {
  const lock = join(web, "package-lock.json");
  const installed = join(web, "node_modules/.package-lock.json");
  if (existsSync(installed) && statSync(installed).mtimeMs >= statSync(lock).mtimeMs) return;
  run("The packages for the React pages could not be downloaded. The first build needs the internet.", "npm ci --ignore-scripts --no-audit --no-fund --loglevel=error", [], { shell: true });
  utimesSync(installed, new Date(), new Date());
}

function describeApi() {
  const read = file => JSON.parse(readFileSync(resolve(web, "../../../../docs/api", file), "utf8"));
  const api = read("v1.json");
  keepTypes("engine", describe(api));

  // What an owner can do only over the internet.
  keepTypes("online", describe(read("online.json")));
  for (const name of [...businesses.map(b => b.name), ...features]) keepTypes(name, describe(api, name));
}

function keepTypes(name, text) {
  const file = join(web, `generated/${name}.d.ts`);
  if (existsSync(file) && readFileSync(file, "utf8") === text) return;
  mkdirSync(dirname(file), { recursive: true });
  writeFileSync(file, text);
}

async function makeFiles() {
  const { build } = await import("vite");

  // The other pages use these files too. A second copy would have a session and a language of its own.
  const shared = {
    name: "shared-with-the-other-pages",
    enforce: "pre",
    resolveId(source, importer) {
      if (!importer || !source.endsWith(".js") || !/^(\.|@pages\/)/.test(source)) return null;
      const file = source.startsWith("@pages/") ? resolve(pages, source.slice("@pages/".length)) : resolve(dirname(importer), source);
      const owner = [{ pages, address: "/screens" }, ...businesses.map(b => ({ pages: b.pages, address: `/screens/businesses/${b.name}` }))].find(o => file.startsWith(o.pages + sep));
      return owner ? { id: `${owner.address}/${relative(owner.pages, file).split(sep).join("/")}`, external: "absolute" } : null;
    },
  };
  const pagesOfBusinesses = Object.fromEntries(businesses.flatMap(b => globSync("*.tsx", { cwd: b.web }).map(file => [`${b.name}/${basename(file, ".tsx")}`, join(b.web, file)])));
  await build({
    configFile: false,
    root: web,
    logLevel: "warn",
    plugins: [shared],
    resolve: { alias: { "@screens": join(web, "src") }, dedupe: ["react", "react-dom"] },
    build: {
      outDir: target,
      emptyOutDir: true,
      target: "es2023",
      modulePreload: false,
      rolldownOptions: {
        input: { application: join(web, "src/application.tsx"), owner: join(web, "src/owner.tsx"), office: join(web, "src/office.tsx"), settings: join(web, "src/settings.tsx"), reports: join(web, "src/reports.tsx"), customers: join(web, "src/customers.tsx"), tax: join(web, "src/tax.tsx"), ...pagesOfBusinesses },
        preserveEntrySignatures: "strict",
        output: {
          format: "es",
          entryFileNames: "[name].js",
          chunkFileNames: ({ moduleIds }) => {
            const owner = businesses.find(b => moduleIds.some(id => id.startsWith(b.web + sep)));
            return owner ? `${owner.name}/[name].js` : "[name].js";
          },
          codeSplitting: { groups: [{ name: "library", test: /node_modules/ }, { name: "shared", test: /src[\\/](shared|frame)/ }] },
        },
      },
    },
  });
  copyFileSync(join(web, "node_modules/react/LICENSE"), join(target, "LICENSE.txt"));
}
