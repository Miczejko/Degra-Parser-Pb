---
paths:
  - "degra-parser-web/**"
---

# Frontend rules

- Angular 22, standalone components, signals and `httpResource` for API calls (see `schedule-api.ts`). Tests are
  Vitest (`npm test -- --no-watch`), lint is angular-eslint, formatting is Prettier (`.prettierrc`).
- `src/app/models.ts` mirrors the API JSON (the parser's `Schedule`, camelCase) by hand: keep it in sync with
  `parser/degra.parser/degra.parser/Models.cs` and the controller DTOs (NFR-MAINT-06).
- Days arrive as English `DayOfWeek` names; `weekdays.ts` holds the order and the Polish labels. All UI text is Polish.
- For any UI or styling work, follow the `frontend-ui` skill (design tokens, mobile-first, WCAG AA, states).
- Don't read `package-lock.json`, `node_modules/` or `dist/`; change dependencies with `npm` commands.
