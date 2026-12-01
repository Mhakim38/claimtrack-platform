/**
 * One-off message passed through router navigation state (e.g. "Claim CLM-... submitted.").
 * Read once and cleared, so a page reload doesn't show it again.
 */
export function takeFlash(): string | null {
  const flash = history.state?.flash ?? null;
  if (flash) history.replaceState({ ...history.state, flash: null }, '');
  return flash;
}
