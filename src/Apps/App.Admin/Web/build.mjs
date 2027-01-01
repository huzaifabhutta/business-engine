// Makes the pages of our own team: node build.mjs TARGET-FOLDER. The shared parts, React and the tools come from the pages of the product, which
// are built first.

import { spawnSync } from "node:child_process";
import { cpSync } from "node:fs";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

const web = dirname(fileURLToPath(import.meta.url));
const screens = resolve(web, "../../../Shared/App.Screens/Web");
const target = resolve(process.argv[2] ?? join(web, "../../../../artifacts/web/try-admin"));

const { status } = spawnSync(process.execPath, [join(screens, "node_modules/typescript/bin/tsc"), "--project", web, "--pretty", "false"], { stdio: "inherit" });
if (status !== 0) {
  console.error("build.mjs : error REACT : The pages of our team have type errors.");
  process.exit(1);
}

const { build } = await import(pathToFileURL(join(screens, "node_modules/vite/dist/node/index.js")).href);
await build({
  configFile: false,
  root: screens,
  logLevel: "warn",
  resolve: { alias: { "@screens": join(screens, "src"), "@pages": resolve(screens, "../Pages") }, dedupe: ["react", "react-dom"] },
  build: {
    outDir: target,
    emptyOutDir: true,
    target: "es2023",
    modulePreload: false,
    rolldownOptions: { input: { admin: join(web, "src/admin.tsx") }, output: { format: "es", entryFileNames: "[name].js" } },
  },
});
cpSync(resolve(web, "../Pages"), target, { recursive: true });
