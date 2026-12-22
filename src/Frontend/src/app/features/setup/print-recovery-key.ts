import { UI_TIMINGS } from '../../core/config/app-constants';

const escape = (text: string) => text.replace(/[&<>"']/g, c => `&#${c.charCodeAt(0)};`);

/**
 * A one-page printout of the recovery key, to keep somewhere safe. English and Arabic (the page is
 * for the owner, not a customer slip), black on white, no network needed.
 */
export function printRecoveryKey(key: string, shopName: string): void {
  const html = `<!doctype html><html lang="en"><head><meta charset="utf-8"><title>PMS recovery key</title><style>
    body { font: 14px/1.6 Arial, sans-serif; color: #000; background: #fff; margin: 24mm; }
    h1 { font-size: 20px; margin: 0 0 4px; } .shop { unicode-bidi: plaintext; margin: 0 0 18px; }
    .key { font: 700 22px/1.5 'Courier New', monospace; letter-spacing: 2px; border: 2px dashed #000; padding: 14px; text-align: center; margin: 12px 0 18px; }
    .ar { direction: rtl; text-align: right; }
  </style></head><body>
    <h1>PMS recovery key</h1>
    <p class="shop">${escape(shopName)}</p>
    <div class="key">${escape(key)}</div>
    <p>Keep this page safe. It opens this shop's backups on another PC and lets the owner set a new password. Anyone holding it can do the same.</p>
    <p class="ar">احتفظ بهذه الورقة في مكان آمن. مفتاح الاسترجاع يفتح النسخ الاحتياطية للمحل على جهاز آخر، ويسمح للمالك بتعيين كلمة مرور جديدة. أي شخص معه هذا المفتاح يقدر يعمل نفس الشيء.</p>
  </body></html>`;
  const frame = document.createElement('iframe');
  frame.setAttribute('aria-hidden', 'true');
  frame.style.cssText = 'position:fixed;width:0;height:0;border:0;inset-inline-start:-9999px';
  document.body.appendChild(frame);
  const doc = frame.contentDocument!;
  doc.open();
  doc.write(html);
  doc.close();
  const win = frame.contentWindow!;
  win.addEventListener('afterprint', () => frame.remove(), { once: true });
  win.focus();
  win.print();
  setTimeout(() => frame.isConnected && frame.remove(), UI_TIMINGS.printFrameCleanupMs);
}
