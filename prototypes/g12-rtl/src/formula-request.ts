export const formulaDigits=(value:string)=>value.trim().replace(/[۰-۹٠-٩]/g,d=>String(d.charCodeAt(0)%16)).replaceAll('٫','.');

const errors:Record<string,string>={
  ContextUnavailable:'نشست منقضی شده است. دوباره وارد شوید.',
  Forbidden:'دسترسی به این اقدام مجاز نیست.',
  NotFound:'مجموعه فرمول پیدا نشد.',
  DuplicateCode:'این کد در شرکت ثبت شده است.',
  StaleConflict:'مجموعه تغییر کرده است. انصراف دهید و جزئیات را دوباره بخوانید.',
  InvalidDefinition:'عنوان سطرها را بررسی کنید و دست‌کم یک فرمول وارد کنید.',
  InvalidDefault:'مقدار پیش‌فرض عدد معتبر نیست.',
  InvalidInput:'مقدارهای عددی، کد و نام را بررسی کنید.',
  InvalidIdentifier:'شناسه باید با حرف انگلیسی یا زیرخط شروع شود و فقط شامل حروف انگلیسی، عدد و زیرخط باشد. نام تابع مجاز نیست.',
  DuplicateIdentifier:'شناسهٔ متغیرها و نتیجه‌ها باید یکتا باشد.',
  Syntax:'ساختار عبارت را بررسی کنید.',
  Complexity:'عبارت از حد مجاز طول یا پیچیدگی بیشتر است.',
  InvalidNumber:'عدد ثابت خارج از دقت یا دامنهٔ مجاز است.',
  UnknownReference:'فقط متغیرها و نتیجهٔ فرمول‌های قبلی قابل ارجاع هستند.',
  UnknownFunction:'این تابع پشتیبانی نمی‌شود.',
  InvalidArguments:'آرگومان‌های تابع، توان یا دقت گرد کردن را بررسی کنید.',
  MissingInput:'مقدار ورودی را وارد کنید.',
  UnknownInput:'شناسهٔ ورودی تعریف نشده است.',
  DuplicateInput:'شناسهٔ ورودی تکراری است.',
  DivisionByZero:'تقسیم بر صفر مجاز نیست.',
  Overflow:'نتیجه از دامنهٔ عددی مجاز خارج است.',
  InvalidBinding:'کالای دارای واحد یا پکیج فعال انتخاب کنید.',
  InvalidOutput:'مقدار خروجی باید نامنفی و تعداد پکیج باید عدد صحیح باشد.'
};

export class FormulaRequestError extends Error {
  constructor(message:string,readonly code:string|undefined){super(message);}
}

export async function formulaReply<T>(response:Response):Promise<T> {
  if(response.ok)return response.json();
  const fault=await response.json().catch(()=>null);
  const code=typeof fault?.code==='string'?fault.code:undefined;
  const message=(code && Object.hasOwn(errors,code)?errors[code]:undefined) ?? 'درخواست قابل انجام نیست.';
  throw new FormulaRequestError([message,fault?.identifier,fault?.position && 'موقعیت '+fault.position].filter(Boolean).join(' · '),code);
}
