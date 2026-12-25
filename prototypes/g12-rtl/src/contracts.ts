// Semantic presentation contracts; these are not wire DTOs or production bindings.
export type ResourceRef = Readonly<{ company: string; id: string }>;
export type ResourceView<T> = Readonly<{ ref: ResourceRef; version: string; facts: T }>;
export type CustomerOrderSummary = Readonly<{ state: 'Open' | 'Accepted' | 'Rejected' }>;
export type SalesOrderSummary = Readonly<{ state: 'Draft' | 'Committed'; committed: number; source: ResourceRef }>;
export type FulfillmentProgress = Readonly<{ state: 'Planned' | 'InProgress' | 'Completed' | 'Cancelled'; allocated: number; departed: number; delivered: number }>;
export type DepartureFact = Readonly<{ fulfillment: ResourceRef; quantity: number }>;
export type DeliveryOutcome = Readonly<{ fulfillment: ResourceRef; delivered: number; receiver: string; document: ResourceRef }>;
export type DeliveryDocument = Readonly<{ ref: ResourceRef; delivery: ResourceRef; receiver: string; quantity: number; historicalDestination: string }>;
export type FailureCode = 'InvalidInput' | 'Unauthorized' | 'NotFound' | 'StaleConflict' | 'BusinessPrecondition' | 'MissingProductPrice' | 'BusinessRuleViolation' | 'TechnicalFailure' | 'UnknownOutcome' | 'IdempotencyConflict' | 'InProgress';
export type Result<T> = { kind: 'success'; value: T; replayed: boolean } | { kind: 'failure'; code: FailureCode; message: string };
export type VersionedRef = ResourceRef & Readonly<{ version: string }>;
export type PresentationPhase = 'unplanned' | 'planned' | 'in-progress' | 'completed';
export type DemoState = 'ready' | 'loading' | 'empty' | 'forbidden' | 'not-found' | 'stale' | 'technical' | 'unknown';
export type OperationalView = Readonly<{ company: string; customerOrder: VersionedRef; salesOrder: VersionedRef; fulfillment: VersionedRef; delivery: VersionedRef | null; document: VersionedRef | null; historicalDestination: string | null; committed: number; allocated: number; departed: number; delivered: number; stock: number; destinationReady: boolean; receiver: string; phase: PresentationPhase }>;
export type PresentationAction = { type: 'plan'; amount: number } | { type: 'depart'; amount: number } | { type: 'deliver'; receiver: string };
export type MaterialCommand = Readonly<{ target: ResourceRef; expectedVersion: string; idempotencyKey: string; action: PresentationAction }>;
export interface OperationalClient { read(company: string): Promise<Result<OperationalView>>; execute(command: MaterialCommand): Promise<Result<OperationalView>>; }
