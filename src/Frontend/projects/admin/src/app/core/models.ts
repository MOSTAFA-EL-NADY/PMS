/** What the admin API sends (PMS.Admin.Application/Features/Auth/Common/AdminAuthDtos.cs). */

/** The two-factor step that follows the password (AdminTokenPurposes). */
export type SignInStep = 'totpSetup' | 'totpVerify';

export interface SignInStepResult {
  stepToken: string;
  expiresAt: string;
  next: SignInStep;
}

export interface TotpSetup {
  /** A PNG data: URI. */
  qrCode: string;
  /** The Base32 key in groups of four, for typing into the app by hand. */
  manualKey: string;
  issuer: string;
  accountName: string;
}

export interface AdminProfile {
  id: string;
  email: string;
  name: string;
  lastLoginAt: string | null;
}

export interface AdminSession {
  token: string;
  expiresAt: string;
  admin: AdminProfile;
}

export type AdminLanguage = 'en' | 'ar';
