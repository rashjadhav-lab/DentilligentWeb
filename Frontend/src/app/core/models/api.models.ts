/** Shapes returned by the ASP.NET Core API. Field names match the JSON (camelCase). */

export interface OtpSentResponse {
  success: boolean;
  message: string;
  otpRequestId: string;
  resendAfterSeconds: number;
  expiresInSeconds: number;
}

export interface ClientSummary {
  clientID: number;
  name: string | null;
  emailAddress: string;
  isAdmin: boolean;
}

export interface AccountChoice {
  clientID: number;
  name: string | null;
  city: string | null;
}

export interface VerifyOtpResponse {
  success: boolean;
  message: string;
  client: ClientSummary | null;
  requiresAccountSelection: boolean;
  accounts: AccountChoice[] | null;
  selectionToken: string | null;
  expiresAt: string | null;
}

export interface MeResponse {
  clientID: number;
  name: string | null;
  emailAddress: string;
  isAdmin: boolean;
  expiresAt: string | null;
}

export interface ClientProfile {
  clientID: number;
  name: string | null;
  emailAddress: string;
  phone: number | null;
  otherPhone: string | null;
  address: string | null;
  area: string | null;
  city: string | null;
  stateCode: string | null;
  scannerID: number | null;
  isActive: boolean;
  isAdmin: boolean;
}

/** RFC 7807 error body. `code` is set by the portal API. */
export interface ApiProblem {
  status?: number;
  title?: string;
  code?: string;
  retryAfterSeconds?: number;
  errors?: Record<string, string[]>;
}

export interface ClientDashboard {
  profile: ClientProfile;
  lastSignInAt: string | null;
  currentSessionStartedAt: string;
  currentSessionEndsAt: string;
}
