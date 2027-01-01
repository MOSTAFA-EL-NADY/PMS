import { createHmac } from 'node:crypto';

/** RFC 6238 codes, as an authenticator app makes them (SHA-1, 6 digits, 30 s), for the e2e tests only. */
const STEP_SECONDS = 30;
const DIGITS = 6;
const BASE32 = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567';

function base32Decode(text: string): Buffer {
  const clean = text.replace(/[\s=-]/g, '').toUpperCase();
  let bits = '';
  for (const char of clean) {
    const value = BASE32.indexOf(char);
    if (value < 0) throw new Error(`Not a base32 key: ${text}`);
    bits += value.toString(2).padStart(5, '0');
  }
  const bytes: number[] = [];
  for (let i = 0; i + 8 <= bits.length; i += 8) bytes.push(parseInt(bits.slice(i, i + 8), 2));
  return Buffer.from(bytes);
}

export function currentStep(now = Date.now()): number {
  return Math.floor(now / 1000 / STEP_SECONDS);
}

export function codeFor(secret: string, step: number): string {
  const counter = Buffer.alloc(8);
  counter.writeBigUInt64BE(BigInt(step));
  const hmac = createHmac('sha1', base32Decode(secret)).update(counter).digest();
  const offset = hmac[hmac.length - 1] & 0x0f;
  const number = (hmac.readUInt32BE(offset) & 0x7fffffff) % 10 ** DIGITS;
  return number.toString().padStart(DIGITS, '0');
}

/**
 * The next code the server takes: it accepts the step before and after the current one, and never a
 * step at or before the last one used (AdminAccountRules / TotpService). Waits when even the next
 * step has been used.
 */
export async function nextCode(secret: string, lastStep: number | null): Promise<{ code: string; step: number }> {
  const now = currentStep();
  const step = Math.max(now - 1, (lastStep ?? now - 2) + 1);
  if (step > now + 1) {
    const waitMs = ((step - 1) * STEP_SECONDS * 1000) - Date.now() + 1000;
    await new Promise(resolve => setTimeout(resolve, Math.max(waitMs, 0)));
  }
  return { code: codeFor(secret, step), step };
}
