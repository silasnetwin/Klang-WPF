using System.Text;
using System.Text.RegularExpressions;

namespace Klang.Core;

/// <summary>Technical vocabulary that turns spoken technology names into their written form.</summary>
/// <remarks>
/// The vocabulary is a curated list of AI coding tools, models, platforms and web terms.
/// <see cref="Terms"/> keeps the original spelling and order, <see cref="ContextBlock"/> is the
/// full Whisper initial-prompt line, and <see cref="Apply"/> maps the variants a speech model
/// commonly emits ("open code", "next js", "super base") back to the canonical term.
/// </remarks>
public static class TechVocabulary
{
    /// <summary>The number of terms in <see cref="Terms"/>.</summary>
    public const int ApproximateTermCount = 305;

    /// <summary>All vocabulary terms in their curated order and spelling.</summary>
    public static IReadOnlyList<string> Terms { get; } = [
        "Vibe Coding",
        "Claude Code",
        "OpenCode",
        "Codex",
        "Cursor",
        "Windsurf",
        "Bolt.new",
        "Lovable",
        "Replit",
        "v0",
        "GitHub Copilot",
        "Gemini CLI",
        "Aider",
        "Cline",
        "Kilo Code",
        "Antigravity",
        "Zed",
        "Devin",
        "OpenHands",
        "Goose",
        "Continue",
        "Amp",
        "Kiro",
        "Crush",
        "OpenClaw",
        "Hermes Agent",
        "Trae",
        "Amazon Q",
        "Tabnine",
        "Codeium",
        "Sourcegraph Cody",
        "Supermaven",
        "Roo Code",
        "Plandex",
        "Sweep",
        "SWE-agent",
        "Bolt",
        "StackBlitz",
        "WebContainers",
        "Base44",
        "WhisperBar",
        "Wispr Flow",
        "Superwhisper",
        "MacWhisper",
        "Talon",
        "Whisper",
        "faster-whisper",
        "whisper.cpp",
        "Ollama",
        "LM Studio",
        "vLLM",
        "llama.cpp",
        "OpenRouter",
        "Hugging Face",
        "Anthropic",
        "OpenAI",
        "Google DeepMind",
        "Mistral",
        "DeepSeek",
        "Qwen",
        "Llama",
        "Grok",
        "Perplexity",
        "Claude",
        "Sonnet",
        "Opus",
        "Haiku",
        "GPT",
        "Gemini",
        "LangChain",
        "LlamaIndex",
        "CrewAI",
        "AutoGen",
        "PydanticAI",
        "Mastra",
        "n8n",
        "Make",
        "Zapier",
        "MCP",
        "Model Context Protocol",
        "API",
        "CLI",
        "IDE",
        "LLM",
        "SLM",
        "RAG",
        "Agent",
        "Subagent",
        "Prompt",
        "System Prompt",
        "Context Window",
        "Token",
        "Embeddings",
        "Fine-Tuning",
        "Halluzination",
        "AGENTS.md",
        "CLAUDE.md",
        ".cursorrules",
        "Frontend",
        "Backend",
        "Full-Stack",
        "Supabase",
        "Firebase",
        "Convex",
        "Appwrite",
        "PocketBase",
        "Clerk",
        "Auth0",
        "Better Auth",
        "Stripe",
        "Lemon Squeezy",
        "Resend",
        "Neon",
        "PlanetScale",
        "Turso",
        "Upstash",
        "Prisma",
        "Drizzle",
        "PostgreSQL",
        "SQLite",
        "MySQL",
        "MongoDB",
        "Redis",
        "Pinecone",
        "Weaviate",
        "Qdrant",
        "Chroma",
        "pgvector",
        "Vercel",
        "Netlify",
        "Railway",
        "Fly.io",
        "Render",
        "Cloudflare",
        "Cloudflare Workers",
        "AWS",
        "GCP",
        "Azure",
        "DigitalOcean",
        "Hetzner",
        "Coolify",
        "Dokploy",
        "Docker",
        "Docker Compose",
        "Kubernetes",
        "GitHub",
        "GitLab",
        "Git",
        "Repository",
        "Commit",
        "Push",
        "Pull",
        "Pull Request",
        "Merge",
        "Rebase",
        "Branch",
        "Checkout",
        "Cherry-pick",
        "Stash",
        "Diff",
        "Fork",
        "Clone",
        "Issue",
        "Changelog",
        "Release",
        "CI/CD",
        "GitHub Actions",
        "Deploy",
        "Staging",
        "Production",
        "localhost",
        "TypeScript",
        "JavaScript",
        "Python",
        "Rust",
        "Go",
        "Swift",
        "Kotlin",
        "HTML",
        "CSS",
        "Tailwind CSS",
        "Shadcn",
        "Radix UI",
        "Lucide",
        "Next.js",
        "React",
        "Vue",
        "Svelte",
        "SvelteKit",
        "Astro",
        "Remix",
        "Nuxt",
        "Node.js",
        "Deno",
        "Bun",
        "FastAPI",
        "Flask",
        "Django",
        "Express",
        "Hono",
        "tRPC",
        "GraphQL",
        "REST API",
        "Webhook",
        "WebSocket",
        "OAuth",
        "JWT",
        "JSON",
        "YAML",
        "TOML",
        "Markdown",
        "Regex",
        "ENV",
        "dotenv",
        "npm",
        "pnpm",
        "yarn",
        "npx",
        "bunx",
        "uv",
        "pip",
        "cargo",
        "brew",
        "tmux",
        "zsh",
        "Bash",
        "PowerShell",
        "Terminal",
        "SSH",
        "SSL",
        "TLS",
        "DNS",
        "CDN",
        "CORS",
        "SSR",
        "CSR",
        "ISR",
        "SPA",
        "PWA",
        "MVP",
        "SaaS",
        "UI",
        "UX",
        "DOM",
        "JSX",
        "TSX",
        "SVG",
        "Canvas",
        "WebGL",
        "Three.js",
        "GSAP",
        "Framer Motion",
        "Expo",
        "React Native",
        "SwiftUI",
        "Tauri",
        "Electron",
        "Zod",
        "Axios",
        "Fetch",
        "Middleware",
        "Endpoint",
        "Payload",
        "Schema",
        "Migration",
        "Query",
        "Index",
        "Cache",
        "Cronjob",
        "Worker",
        "Queue",
        "Serverless",
        "Edge Function",
        "Container",
        "Microservice",
        "Monorepo",
        "Turborepo",
        "Vite",
        "Webpack",
        "ESLint",
        "Prettier",
        "Biome",
        "Vitest",
        "Playwright",
        "Cypress",
        "Jest",
        "PostHog",
        "Sentry",
        "Linear",
        "Notion",
        "Figma",
        "Framer",
        "Webflow",
        "Bubble",
        "FlutterFlow",
        "Strapi",
        "Sanity",
        "Payload CMS",
        "Directus",
        "Refactor",
        "Debugging",
        "Codebase",
        "Boilerplate",
        "Dependency",
        "Package",
    ];

    /// <summary>The complete initial-prompt line for Whisper-style context fields.</summary>
    public const string ContextBlock =
        "Vibe Coding, Claude Code, OpenCode, Codex, Cursor, Windsurf, Bolt.new, Lovable, Replit, v0, " +
        "GitHub Copilot, Gemini CLI, Aider, Cline, Kilo Code, Antigravity, Zed, Devin, OpenHands, Goose, " +
        "WhisperBar, Wispr Flow, Superwhisper, MacWhisper, Ollama, LM Studio, OpenRouter, Anthropic, OpenAI, " +
        "DeepSeek, Qwen, MCP, API, CLI, IDE, LLM, RAG, Agent, Subagent, Prompt, System Prompt, Context Window, " +
        "Token, AGENTS.md, CLAUDE.md, Frontend, Backend, Full-Stack, Supabase, Firebase, Convex, Clerk, " +
        "Stripe, Resend, Neon, Prisma, Drizzle, PostgreSQL, SQLite, MongoDB, Redis, Vercel, Netlify, Railway, " +
        "Fly.io, Cloudflare, Coolify, Dokploy, Docker, Kubernetes, GitHub, GitLab, Repository, Commit, " +
        "Pull Request, Merge, Rebase, Deploy, localhost, TypeScript, JavaScript, Python, Rust, Tailwind CSS, " +
        "Shadcn, Next.js, React, Vue, Svelte, Astro, Node.js, Bun, FastAPI, Hono, tRPC, GraphQL, REST API, " +
        "Webhook, WebSocket, OAuth, JWT, JSON, YAML, Markdown, dotenv, npm, pnpm, uv, tmux, zsh, Bash, SSH, " +
        "CORS, SSR, PWA, MVP, SaaS, Tauri, Electron, Zod, Vite, Vitest, Playwright, PostHog, Sentry, Figma, " +
        "Refactor, Debugging.";

    /// <summary>
    /// Prioritized anchors for prompt fields with a small budget, most important first.
    /// The list joins to roughly 200 characters with ", " separators and keeps every name
    /// separate so the model never sees slash-combined products. The full
    /// <see cref="ContextBlock"/> remains available when a larger prompt is accepted.
    /// </summary>
    public static IReadOnlyList<string> PromptAnchors { get; } = [
        "Vibe Coding",
        "Claude Code",
        "OpenCode",
        "Codex",
        "Cursor",
        "Windsurf",
        "WhisperBar",
        "Wispr Flow",
        "faster-whisper",
        "whisper.cpp",
        "Ollama",
        "MCP",
        "Supabase",
        "Next.js",
        "Tailwind CSS",
        "TypeScript",
        "PostgreSQL",
        "FastAPI",
        "AGENTS.md",
    ];

    // Everyday English words that are also product names. They never receive the bare
    // lowercase variant, so ordinary dictation ("make it go", "the cursor moved") is left
    // alone; their split or multiword forms ("pull request") are still corrected.
    private static readonly HashSet<string> Exclusions = new(StringComparer.OrdinalIgnoreCase)
    {
        "Go", "Make", "Render", "Cursor", "Rust", "Swift", "Python", "Flask", "Bun", "Expo",
        "Neon", "Stripe", "Clerk", "Notion", "Linear", "Sanity", "Bubble", "Chroma", "Convex", "Railway",
        "Azure", "Drizzle", "Payload", "Index", "Query", "Cache", "Worker", "Queue", "Container",
        "Branch", "Commit", "Push", "Pull", "Merge", "Rebase", "Checkout", "Stash", "Diff", "Fork",
        "Clone", "Issue", "Release", "Deploy", "Staging", "Production", "Repository", "Frontend", "Backend", "Agent",
        "Prompt", "Token", "Middleware", "Endpoint", "Schema", "Migration", "Package", "Dependency", "Refactor", "Debugging",
        "Codebase", "Boilerplate", "Canvas", "Fetch",
        "React", "Continue", "Express", "Remix", "Bolt", "Goose", "Crush", "Sweep", "Amp", "Talon",
        "Whisper", "Yarn", "Cargo", "Brew", "Bash", "Terminal", "Sentry",
    };

    // Heard-forms that the mechanical rules cannot derive from the canonical spelling.
    private static readonly Dictionary<string, string[]> PhoneticVariants = new(StringComparer.Ordinal)
    {
        ["Supabase"] = ["super base", "superbase"],
        ["PostgreSQL"] = ["postgres sql", "postgres sequel"],
        ["Tailwind CSS"] = ["tail wind css"],
    };

    private const string WordBoundaryStart = @"(?<![\p{L}\p{N}_])";
    private const string WordBoundaryEnd = @"(?![\p{L}\p{N}_])";

    private static readonly Lazy<CorrectionEngine> Engine =
        new(CorrectionEngine.Create, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>
    /// Rewrites heard variants of technical terms to their canonical spelling.
    /// Blank input is returned unchanged; the work is a single compiled regex pass.
    /// </summary>
    public static string Apply(string text) =>
        string.IsNullOrWhiteSpace(text) ? text : Engine.Value.Apply(text);

    private static void AddVariants(string term, Dictionary<string, string> variants)
    {
        var lower = term.ToLowerInvariant();

        // (a) The lowercase spelling, unless it is an everyday word (see Exclusions).
        if (!string.Equals(lower, term, StringComparison.Ordinal) && !Exclusions.Contains(lower))
            Add(variants, lower, term);

        // (b) Dots, dashes, underscores and slashes are spoken as spaces ("next js", "ci cd").
        var spaced = term.Replace('.', ' ').Replace('-', ' ').Replace('_', ' ').Replace('/', ' ');
        if (!string.Equals(spaced, term, StringComparison.Ordinal))
            Add(variants, spaced.ToLowerInvariant(), term);

        // (c) camelCase and PascalCase are split into words ("open code", "postgre sql").
        var split = SplitCamelCase(term);
        if (split.Contains(' '))
            Add(variants, split.ToLowerInvariant(), term);

        // (d) Multiword terms also keep their fully lowercased phrase ("pull request").
        if (term.Contains(' '))
            Add(variants, lower, term);

        // (e) Handwritten heard-forms that the rules above cannot derive.
        if (PhoneticVariants.TryGetValue(term, out var heardForms))
            foreach (var heard in heardForms)
                Add(variants, heard, term);
    }

    /// <summary>Adds a variant once; the first term in vocabulary order keeps a shared spelling.</summary>
    private static void Add(Dictionary<string, string> variants, string variant, string canonical)
    {
        if (!string.IsNullOrWhiteSpace(variant))
            variants.TryAdd(variant, canonical);
    }

    /// <summary>Splits "OpenCode", "FastAPI" and "PostgreSQL" into separate words.</summary>
    private static string SplitCamelCase(string term)
    {
        var builder = new StringBuilder(term.Length + 8);
        for (var i = 0; i < term.Length; i++)
        {
            var current = term[i];
            if (i > 0 && char.IsUpper(current))
            {
                var previous = term[i - 1];
                var nextIsLower = i + 1 < term.Length && char.IsLower(term[i + 1]);
                if (char.IsLower(previous) || char.IsDigit(previous) || (char.IsUpper(previous) && nextIsLower))
                    builder.Append(' ');
            }
            builder.Append(current);
        }
        return builder.ToString();
    }

    /// <summary>The compiled matcher and its variant-to-term map, built once on first use.</summary>
    private sealed class CorrectionEngine
    {
        private readonly Dictionary<string, string> _canonicalByVariant;
        private readonly Regex _regex;
        private readonly MatchEvaluator _evaluate;

        private CorrectionEngine(Dictionary<string, string> canonicalByVariant, Regex regex)
        {
            _canonicalByVariant = canonicalByVariant;
            _regex = regex;
            _evaluate = Replace;
        }

        public static CorrectionEngine Create()
        {
            var variants = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var term in Terms)
                AddVariants(term, variants);

            // Longest variant first so "git hub actions" wins over "git hub" and "git".
            var alternation = string.Join("|", variants.Keys
                .OrderByDescending(variant => variant.Length)
                .ThenBy(variant => variant, StringComparer.Ordinal)
                .Select(Regex.Escape));

            var regex = new Regex(
                WordBoundaryStart + "(?:" + alternation + ")" + WordBoundaryEnd,
                RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

            return new CorrectionEngine(variants, regex);
        }

        public string Apply(string text) => _regex.Replace(text, _evaluate);

        private string Replace(Match match)
        {
            if (_canonicalByVariant.TryGetValue(match.Value.ToLowerInvariant(), out var canonical))
                return canonical;
            return match.Value;
        }
    }
}
