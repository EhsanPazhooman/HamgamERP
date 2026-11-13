// Proposed transport conversion only; no routes, HTTP calls or authorization are implemented.
import type { FailureCode, ResourceRef, Result } from './contracts';
export type CandidateRef = Readonly<{ companyId: string; objectType: string; id: string }>;
export type CandidateQuantity = Readonly<{ amount: string; uom: string }>;
export type CandidateError = Readonly<{ code: FailureCode; message: string }>;
export function fromCandidateRef(value: CandidateRef, company: string, objectType: string): ResourceRef {
  if (!company || value.companyId !== company || value.objectType !== objectType || !value.id.trim()) throw new Error('Invalid resource provenance');
  return {company:value.companyId,id:value.id};
}
// The candidate transports an exact decimal string. Numeric presentation quantities are accepted
// only as safe integers; decimal formatting/precision requires a separate approved policy.
export function quantityFromPresentation(amount: number, uom: string): CandidateQuantity {
  if (!Number.isSafeInteger(amount) || amount < 0 || !uom.trim()) throw new Error('Quantity requires exact nonnegative integer and UoM');
  return {amount:String(amount),uom};
}
export function fromCandidateError(error: CandidateError): Result<never> {
  return {kind:'failure',code:error.code,message:error.message};
}
export function fromCandidateCommand<T>(outcome: { resource: T; replayed: boolean }): Result<T> {
  return {kind:'success',value:outcome.resource,replayed:outcome.replayed};
}
