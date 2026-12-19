/**
 * Wraps user data that goes inside a translated sentence (a name passed as a translation param) in
 * Unicode first-strong isolate marks (FSI … PDI): the string equivalent of <bdi>. An English name then
 * keeps its own order inside an Arabic sentence, and the sentence keeps the page's direction, even when
 * the name comes first ("{{ name }} موجود في الملف…").
 */
const FIRST_STRONG_ISOLATE = '\u2068';
const POP_DIRECTIONAL_ISOLATE = '\u2069';

export function isolate(text: string | null | undefined): string {
  return text ? FIRST_STRONG_ISOLATE + text + POP_DIRECTIONAL_ISOLATE : '';
}
