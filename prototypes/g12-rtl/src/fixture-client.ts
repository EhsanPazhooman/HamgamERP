// TEST-ONLY adapter. Its key scope, version values and state are not production policy.
import { initialFixture, simulate } from './model';
import type { MaterialCommand, OperationalClient, OperationalView, Result } from './contracts';
export interface DemoControls { setDestinationReady(ready: boolean): void; reset(): void; }
export function createFixtureClient(): { client: OperationalClient; controls: DemoControls } {
  let data = initialFixture(); let revision = 1;
  const outcomes = new Map<string, { request: string; outcome: OperationalView }>();
  const clone = (value: OperationalView): OperationalView => structuredClone(value);
  const client: OperationalClient = {
    async read(company) { return company === data.company ? {kind:'success',value:clone(data),replayed:false} : {kind:'failure',code:'NotFound',message:'رکورد یافت نشد.'}; },
    async execute(command: MaterialCommand): Promise<Result<OperationalView>> {
      const request = JSON.stringify(command); const previous = outcomes.get(command.idempotencyKey);
      if (previous) return previous.request === request ? {kind:'success',value:clone(previous.outcome),replayed:true} : {kind:'failure',code:'IdempotencyConflict',message:'کلید قبلاً برای درخواست دیگری استفاده شده است.'};
      const expected = command.action.type === 'plan' ? data.salesOrder : data.fulfillment;
      if (command.target.company !== data.company || command.target.id !== expected.id) return {kind:'failure',code:'NotFound',message:'رکورد یافت نشد.'};
      if (command.expectedVersion !== expected.version) return {kind:'failure',code:'StaleConflict',message:'نسخه تغییر کرده است؛ اطلاعات را بازخوانی کنید.'};
      const outcome = simulate(data,command.action);
      if (!outcome.ok) return {kind:'failure',code:'BusinessPrecondition',message:outcome.message};
      revision++; data = {...outcome.value,fulfillment:{...outcome.value.fulfillment,version:`fixture-version-${revision}`}};
      outcomes.set(command.idempotencyKey,{request,outcome:clone(data)});
      return {kind:'success',value:clone(data),replayed:false};
    },
  };
  return {client,controls:{setDestinationReady(ready) {data={...data,destinationReady:ready};},reset() {data=initialFixture();revision=1;outcomes.clear();}}};
}
