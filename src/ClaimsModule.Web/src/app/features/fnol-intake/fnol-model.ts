import {
  CauseOfLossCode,
  CreateClaimRequest,
  InitialReserveInput,
  PartyInput,
  Policy,
  ReserveComponentType,
  RiskObjectInput,
} from '../../core/api/api.models';
import { toDateOnly } from '../../shared/forms';

/** Business limits mirrored for form hints (LossEvent / ClaimRiskObject / ReserveTransaction in the API). */
export const FNOL_LIMITS = {
  descriptionMin: 20,
  location: 500,
  assetDescription: 500,
  assetReference: 255,
  changeReason: 500,
} as const;

export interface FnolValues {
  policy: Policy | null;
  unknownPolicy: boolean;
  lossDate: Date;
  causeOfLoss: CauseOfLossCode;
  lossDescription: string;
  lossLocation: string;
  estimatedLossAmount: number | null;
  parties: PartyInput[];
  riskObjects: RiskObjectInput[];
  reserve: { component: ReserveComponentType; amount: number; changeReason: string } | null;
}

export function buildCreateClaimRequest(values: FnolValues): CreateClaimRequest {
  const reserve: InitialReserveInput | null =
    values.reserve && !values.unknownPolicy
      ? { component: values.reserve.component, amount: values.reserve.amount, changeReason: values.reserve.changeReason.trim() || null }
      : null;
  return {
    policyId: values.unknownPolicy ? null : (values.policy?.policyId ?? null),
    lossDate: values.lossDate.toISOString(),
    lossDescription: values.lossDescription.trim(),
    lossLocation: values.lossLocation.trim() || null,
    causeOfLossCode: values.causeOfLoss.code,
    estimatedLossAmount: values.estimatedLossAmount ?? null,
    policeReportNumber: null,
    parties: values.parties,
    riskObjects: values.riskObjects,
    initialReserve: reserve,
    notes: null,
  };
}

/** Loss date from the date picker plus the optional time picker (00:00 when no time is given). */
export function combineLossDate(day: Date | null, time: Date | null): Date | null {
  if (!day) {
    return null;
  }
  const combined = new Date(day.getFullYear(), day.getMonth(), day.getDate());
  if (time) {
    combined.setHours(time.getHours(), time.getMinutes(), 0, 0);
  }
  return combined;
}

export type InForceState = 'in-force' | 'outside' | 'expired';

/**
 * [S] §11.2 in-force indicator: green when the loss date falls within the policy period, amber when the policy is
 * expired or the date is outside the window. Compares local calendar dates, like BR-C-02 (Q-22).
 */
export function inForceState(policy: Policy, lossDate: Date | null): InForceState {
  if (policy.status === 'Expired') {
    return 'expired';
  }
  if (!lossDate) {
    return 'in-force';
  }
  return coversDate(policy, lossDate) ? 'in-force' : 'outside';
}

/**
 * Warnings the API will record on the Draft ([S] §11.2 "confirmation dialog if any Warning validation issues exist").
 * Display-only prediction from the entered data; the API's response is authoritative.
 */
export function predictedWarnings(policy: Policy | null, unknownPolicy: boolean, lossDate: Date | null): string[] {
  if (unknownPolicy || !policy) {
    return ['No policy is linked (BR-C-06). Reserves stay blocked until a policy is linked.'];
  }
  if (lossDate && !coversDate(policy, lossDate)) {
    return [
      `The loss date is outside the policy period ${policy.effectiveDate} – ${policy.expirationDate} (BR-C-02). ` +
        'It must be acknowledged before the claim can be opened.',
    ];
  }
  return [];
}

export function coversDate(policy: Policy, lossDate: Date): boolean {
  const day = toDateOnly(lossDate);
  return day >= policy.effectiveDate && day <= policy.expirationDate;
}

/** Which stepper step an API error key belongs to (0 = policy & loss, 1 = parties & risk objects, 2 = reserve). */
export function stepOfErrorKey(key: string): 0 | 1 | 2 {
  const k = key.toLowerCase();
  if (k.startsWith('parties') || k.startsWith('claimparties') || k.startsWith('riskobjects')) {
    return 1;
  }
  if (k.startsWith('initialreserve')) {
    return 2;
  }
  return 0;
}
