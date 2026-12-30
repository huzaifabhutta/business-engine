// Turns the description of the API into types, so that a page cannot ask for something that the engine does not know.
// With the name of a module, it describes what this module adds, for the pages of that kind of business.

export function describe(api, module = null) {
  const parts = { commands: [], queries: [] };
  for (const [path, { post }] of Object.entries(api.paths)) {
    const [, kind, owner, name] = /^\/v1\/(commands|queries)\/(?:(\w+)\.)?(\w+)$/.exec(path) ?? [];
    if (!kind || (owner ?? null) !== module) continue;
    parts[kind].push(`  ${owner ? `"${owner}.${name}"` : name}: { asks: ${typeOf(contentOf(post.requestBody), 2)}; gives: ${typeOf(contentOf(post.responses[200]).properties.result, 2)} };`);
  }
  return `// Made by build.mjs from docs/api/v1.json. Changes here are lost.

/** What each command takes and gives back. */
export interface Commands {
${parts.commands.join("\n")}
}

/** What each query takes and gives back. */
export interface Queries {
${parts.queries.join("\n")}
}

${module ? "" : `/** What a device knows about its site. */
export type Site = ${typeOf(contentOf(api.paths["/v1/site"].get.responses[200]).properties.result, 0)};
`}`;
}

const contentOf = part => part.content["application/json"].schema;

function typeOf(schema, depth) {
  if (!schema) return "null";
  if (schema.enum) return schema.enum.map(value => JSON.stringify(value)).join(" | ");
  const kinds = [schema.type].flat();
  if (kinds.length === 1 && kinds[0] === undefined) return "unknown";
  return kinds.map(kind => plainType(kind, schema, depth)).join(" | ");
}

function plainType(kind, schema, depth) {
  switch (kind) {
    case "null": case "boolean": case "string": return kind;
    case "integer": case "number": return "number";
    case "array": return `Array<${typeOf(schema.items, depth)}>`;
    case "object": return objectType(schema, depth);
    default: throw new Error(`The description has a type that this script does not know: ${kind}`);
  }
}

function objectType({ properties, required = [], additionalProperties }, depth) {
  if (!properties) return typeof additionalProperties === "object" ? `Record<string, ${typeOf(additionalProperties, depth)}>` : "Record<string, never>";
  const space = " ".repeat(depth + 2);
  const lines = Object.entries(properties).map(([name, schema]) => `${space}${JSON.stringify(name)}${required.includes(name) ? "" : "?"}: ${typeOf(schema, depth + 2)};`);
  return `{\n${lines.join("\n")}\n${" ".repeat(depth)}}`;
}
