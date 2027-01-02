/** The admin panel's list sizes and input limits, each written once. */

/** Rows per page of the shops, users, timeline and notes lists (AdminLimits.DefaultPageSize on the server). */
export const ADMIN_PAGE_SIZE = 25;

/** The shortest email search across every shop (AdminLimits.MinUserSearchLength on the server). */
export const MIN_USER_SEARCH = 3;

/** The longest search (AdminLimits.MaxSearchLength on the server). */
export const MAX_SEARCH = 256;

/** The longest admin note, or reason note (FieldLengths.AdminNote on the server). */
export const MAX_ADMIN_NOTE = 1000;

/** How long a password link works (PasswordResetRules.TokenLifetimeMinutes on the server). */
export const PASSWORD_LINK_MINUTES = 30;

/** Pause after typing before a search runs. */
export const SEARCH_DEBOUNCE_MS = 300;
