// Parameter metadata read from spec/schemas/procgen-request.v1.json (the single source of truth),
// plus URL state: ?g=maze.wilson&seed=42&w=31&h=31 (complex values are JSON-encoded).

export interface ParamSpec {
  name: string;
  kind: "int" | "enum" | "json";
  min?: number;
  max?: number;
  odd?: boolean;
  options?: string[];
  description?: string;
}

interface SchemaNode {
  type?: string | string[];
  minimum?: number;
  maximum?: number;
  enum?: string[];
  not?: { multipleOf?: number };
  description?: string;
  properties?: Record<string, SchemaNode>;
  oneOf?: SchemaNode[];
}

interface RequestSchema {
  properties: { generator: { enum: string[] } };
  allOf: { if: { properties: { generator: { const: string } } }; then: { properties: { params: { properties: Record<string, SchemaNode> } } } }[];
}

export function generatorIds(schema: RequestSchema): string[] {
  return schema.properties.generator.enum;
}

export function paramSpecs(schema: RequestSchema, generator: string): ParamSpec[] {
  const rule = schema.allOf.find((r) => r.if.properties.generator.const === generator);
  if (!rule) return [];
  return Object.entries(rule.then.properties.params.properties).map(([name, s]) => {
    if (s.type === "integer") {
      return { name, kind: "int", min: s.minimum, max: s.maximum, odd: s.not?.multipleOf === 2, description: s.description } satisfies ParamSpec;
    }
    if (s.enum) return { name, kind: "enum", options: s.enum, description: s.description } satisfies ParamSpec;
    if (s.oneOf) {
      const e = s.oneOf.find((o) => o.enum);
      return { name, kind: "enum", options: [...(e?.enum ?? []), "custom (JSON)"], description: s.description } satisfies ParamSpec;
    }
    return { name, kind: "json", description: s.description } satisfies ParamSpec;
  });
}

export interface PlaygroundState {
  generator: string;
  seed: string;
  params: Record<string, unknown>;
  compareSeed?: string;
}

const RESERVED = new Set(["g", "seed", "vs"]);

export function stateToQuery(s: PlaygroundState): string {
  const q = new URLSearchParams();
  q.set("g", s.generator);
  q.set("seed", s.seed);
  for (const [k, v] of Object.entries(s.params)) {
    q.set(k, typeof v === "string" ? v : JSON.stringify(v));
  }
  if (s.compareSeed) q.set("vs", s.compareSeed);
  return "?" + q.toString();
}

export function queryToState(search: string, fallback: PlaygroundState): PlaygroundState {
  const q = new URLSearchParams(search);
  const g = q.get("g");
  if (!g) return fallback;
  const params: Record<string, unknown> = {};
  for (const [k, v] of q.entries()) {
    if (RESERVED.has(k)) continue;
    params[k] = parseValue(v);
  }
  return { generator: g, seed: q.get("seed") ?? "0", params, compareSeed: q.get("vs") ?? undefined };
}

/** JSON when it parses (31, [1,2], {"a":1}), else the raw string ("L"). Same rule as `pgk --param`. */
export function parseValue(v: string): unknown {
  try {
    return JSON.parse(v);
  } catch {
    return v;
  }
}

export function buildRequest(s: { generator: string; seed: string; params: Record<string, unknown> }): string {
  return JSON.stringify({ schema: "procgen-request.v1", generator: s.generator, seed: s.seed, params: s.params });
}

/** Random u64 seed as a decimal string (crypto-quality is irrelevant; it only picks a world). */
export function randomSeed(): string {
  const a = new Uint32Array(2);
  crypto.getRandomValues(a);
  return ((BigInt(a[0]!) << 32n) | BigInt(a[1]!)).toString();
}

export function canonical(v: unknown): string {
  if (Array.isArray(v)) return "[" + v.map(canonical).join(",") + "]";
  if (v && typeof v === "object") {
    const o = v as Record<string, unknown>;
    return "{" + Object.keys(o).sort().map((k) => JSON.stringify(k) + ":" + canonical(o[k])).join(",") + "}";
  }
  return JSON.stringify(v);
}
