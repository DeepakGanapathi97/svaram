/** @type {import('tailwindcss').Config} */
module.exports = {
  content: [
    "./app/**/*.{js,ts,jsx,tsx,mdx}",
    "./pages/**/*.{js,ts,jsx,tsx,mdx}",
    "./components/**/*.{js,ts,jsx,tsx,mdx}",
  ],
  theme: {
    extend: {
      colors: {
        // Design system v4 (design-system/tokens.json), via app/svaram-tokens.css under .sv-theme.
        sv: {
          canvas: "var(--sv-bg-canvas)",
          surface: "var(--sv-bg-surface)",
          raised: "var(--sv-bg-raised)",
          inset: "var(--sv-bg-inset)",
          selected: "var(--sv-bg-selected)",
          ink: "var(--sv-text-primary)",
          ink2: "var(--sv-text-secondary)",
          muted: "var(--sv-text-muted)",
          "on-selected": "var(--sv-text-on-selected)",
          "on-accent": "var(--sv-text-on-accent)",
          hairline: "var(--sv-border-hairline)",
          strong: "var(--sv-border-strong)",
          accent: "var(--sv-accent-base)",
          "accent-strong": "var(--sv-accent-strong)",
          "accent-ink": "var(--sv-accent-ink)",
          "accent-wash": "var(--sv-accent-wash)",
          ring: "var(--sv-accent-ring)",
          success: "var(--sv-status-success)",
          "success-ink": "var(--sv-status-success-ink)",
          "success-wash": "var(--sv-status-success-wash)",
          error: "var(--sv-status-error)",
          "error-ink": "var(--sv-status-error-ink)",
          "error-wash": "var(--sv-status-error-wash)",
        },
        background: "#0c0d12",
        surface: {
          50: "#181b24",
          100: "#14161e",
          200: "#111218",
          DEFAULT: "#12141c",
          border: "rgba(255, 255, 255, 0.08)",
          hover: "rgba(255, 255, 255, 0.04)"
        },
        brand: {
          50: "#fffbeb",
          100: "#fef3c7",
          200: "#fde68a",
          300: "#fcd34d",
          400: "#fbbf24",
          500: "#f59e0b",
          600: "#d97706",
          700: "#b45309",
          800: "#92400e",
          900: "#78350f",
          DEFAULT: "#f59e0b",
        }
      },
      borderRadius: {
        "sv-card": "var(--sv-radius-card)",
        "sv-control": "var(--sv-radius-control)",
        "sv-compact": "var(--sv-radius-compact)",
        "sv-micro": "var(--sv-radius-micro)",
      },
      transitionTimingFunction: { sv: "var(--sv-ease)" },
      fontFamily: {
        sans: ['Inter', 'system-ui', '-apple-system', 'sans-serif'],
        mono: ['JetBrains Mono', 'Menlo', 'Monaco', 'Courier New', 'monospace'],
      }
    },
  },
  plugins: [],
};
