---
name: frontend-ui
description: Build or restyle a screen or component in degra-parser-web (Angular) so it is mobile-first, accessible (WCAG 2.1 AA), consistent with the app's design tokens and has loading, error and empty states. Use for any UI work - a new view (week view, "teraz / następne", group picker), a layout change, styling, or UI copy.
---

# Frontend UI

Requirements this follows: NFR-UX-02 (mobile-first from 360 px, no horizontal scroll in the day view), NFR-UX-03
(WCAG 2.1 AA: contrast, keyboard, form labels, touch targets ≥ 44 px, information not by colour alone), NFR-UX-04
(Polish UI), NFR-PERF-04 (initial bundle < 250 kB gzip), FR-APP-04 (dark mode following the system, M9).

## 1. Design tokens first

All colours, spacing, font sizes, radii and the focus ring are CSS custom properties in `src/styles.scss`; component
styles use only `var(--…)`, never raw hex values or magic pixel numbers.

If `styles.scss` has no tokens yet (the first UI task), propose a small set and get the user's OK before using it:
- colours as roles, not names: `--color-bg`, `--color-surface`, `--color-text`, `--color-text-muted`,
  `--color-border`, `--color-accent`, `--color-danger`, plus one colour per class type (lecture, lab, exercise…);
- a `@media (prefers-color-scheme: dark)` block that redefines the same roles, so dark mode costs nothing later;
- spacing scale (`--space-1` … `--space-6`, 4 px steps), type scale (`--text-sm/md/lg/xl`, base 16 px), `--radius`,
  `--focus-ring`;
- one layout breakpoint (`48rem`) unless a design needs more; base styles are for mobile, `min-width` queries add
  the desktop layout.
Check every text/background pair for contrast ≥ 4.5:1 (≥ 3:1 for large text and UI borders/icons), in both themes.

No UI component library (Angular Material, PrimeNG, Tailwind…) without asking the user: it affects the bundle
budget and is a project decision (would get an ADR in `docs/05-decyzje.md`).

## 2. Layout and content

- Design for 360 px first. Wide tables don't fit: on mobile show a class as a card/list item (time and room
  prominent, subject, then type · teacher · group), switch to a table or grid only above the breakpoint.
- Times are the main scanning axis: put them first, use `<time>`, tabular numerals (`font-variant-numeric: tabular-nums`).
- Class type is shown as text (or short label) **and** colour, never colour alone.
- Semantic HTML: one `<h1>` per view, headings in order, `<main>`/`<nav>`, lists as `<ul>`, real tables as
  `<table>` with `<th scope>`.
- Interactive things are `<button>` or `<a routerLink>`, never a clickable `<div>`; each is ≥ 44 × 44 px and has a
  visible `:focus-visible` style using `--focus-ring`. Form fields have a `<label>`.
- UI text is Polish, short and concrete ("Nie udało się pobrać planu. Spróbuj ponownie."). For larger copy work use
  the `design:ux-copy` skill if it is installed.

## 3. States

Every view that loads data handles all of them (with `httpResource`: `isLoading()`, `error()`, `value()`):
- **loading**: a placeholder that keeps the layout from jumping, container marked `aria-busy="true"`;
- **error**: a Polish message plus a "Spróbuj ponownie" button calling `.reload()`;
- **empty**: explains why there is nothing (no classes that day, no schedule chosen) and what to do next;
- status changes announced with `aria-live="polite"` where the user would otherwise miss them.

## 4. Angular conventions

- Standalone components, signals, `computed` for derived data, `@if`/`@for` with `track` on a stable key (not `$index`
  when items have an identity).
- Styles in the component's `.scss`, scoped by Angular; no `::ng-deep`, no `!important`; global styles only for tokens,
  resets and base typography in `styles.scss`.
- Keep the `anyComponentStyle` budget in `angular.json`; if it is hit, move shared styles to tokens or a partial
  instead of raising the budget.

## 5. Verify

1. Vitest: a test per state (loading, error with retry, empty, data), querying by role and visible text, not by CSS
   class. `npm test -- --no-watch`, `npm run lint`, `npm run build` (watch the bundle size in the build output).
2. Look at it: run the app (`npm start`, API running) and take screenshots at 360 px and ~1280 px, light and dark,
   using the `run` skill or a browser tool if available. Check keyboard-only navigation (Tab order, focus visible).
3. If the `design:accessibility-review` or `design:design-critique` skills are installed, run them on the screenshots.
4. Put the 360 px and desktop screenshots in the PR (template's Screenshots section).
