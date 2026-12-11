<div dir="rtl">

<h1 dir="rtl">NetSwitch — سوئیچر تک‌کلیک بین وای‌فای و اینترنت سیمی در ویندوز</h1>

یک ابزار **متن‌باز (Open Source)**، فوق‌العاده سبک و بومی برای ویندوز ۱۰ و ۱۱ که به شما اجازه می‌دهد تنها با **یک کلیک** (از طریق آیکون کنار ساعت یا شورتکات) بین کارت شبکه **Wi-Fi** و کارت شبکه **سیمی (Ethernet)** جابه‌جا شوید؛ بدون نیاز به باز کردن پنجره‌های Settings یا Control Panel و بدون دست‌کاری آداپتورهای مجازی VPN.

---

<h2 dir="rtl">چرا این پروژه ساخته شد و متن‌باز است؟</h2>

روی سیستم‌هایی که هم‌زمان دارای وای‌فای، پورت شبکه سیمی و چندین آداپتور مجازی VPN (مانند Kerio، Fortinet، WireSock، OpenVPN و TAP) هستند، روشن و خاموش کردن دستی کارت شبکه اصلی یا استفاده از اسکریپت‌های عمومی ممکن است زمان‌بر باشد یا آداپتورهای اشتباهی را غیرفعال کند.

**NetSwitch** به‌صورت **متن‌باز (Open Source)** تحت مجوز **MIT** منتشر شده است تا همه‌کس بتواند کد منبع آن را بررسی کند، بدون هیچ وابستگی و نصب‌کننده پیچیده‌ای مستقیماً روی ویندوز خود کامپایل و اجرا کند، و در صورت نیاز آن را توسعه دهد.

---

<h2 dir="rtl">ویژگی‌ها و کارهای انجام‌شده در پروژه</h2>

<ul dir="rtl">
  <li><strong>آیکون رنگی پویا در نوار وظیفه (System Tray):</strong> آیکون اختصاصی ساخته‌شده با <code>GDI+</code> کنار ساعت ویندوز وضعیت فعلی را با رنگ و شکل متمایز نشان می‌دهد:
    <ul dir="rtl">
      <li><strong>سبز:</strong> فقط آداپتور <code>Wi-Fi</code> فعال است.</li>
      <li><strong>آبی:</strong> فقط آداپتور سیمی (<code>Ethernet</code>) فعال است.</li>
      <li><strong>زرد:</strong> هر دو آداپتور فعال هستند.</li>
      <li><strong>قرمز:</strong> هر دو غیرفعال هستند یا نام آداپتور در فایل تنظیمات پیدا نشده است.</li>
    </ul>
  </li>
  <li><strong>تغییر امن با اولویت حفظ اتصال (Enable-First Toggle):</strong> هنگام تعویض شبکه، برنامه <strong>ابتدا</strong> کارت شبکه مقصد را فعال (<code>admin=enable</code>) می‌کند و <strong>تنها در صورت موفقیت</strong>، کارت شبکه قبلی را غیرفعال (<code>admin=disable</code>) می‌نماید. بنابراین اگر کارت مقصد مشکلی داشته باشد، اتصال فعلی شما قطع نمی‌شود.</li>
  <li><strong>امنیت و پنجره تایید UAC:</strong> خودِ آیکون کنار ساعت با دسترسی معمولی کاربر (<code>asInvoker</code>) اجرا می‌شود و تنها هنگام تغییر وضعیت کارت شبکه، پنجره تایید استاندارد ویندوز (UAC) را برای اجرای موقت تغییر با دستور <code>netsh</code> درخواست می‌کند. در صورت زدن <code>No</code> در پنجره UAC، عملیات به‌آرامی لغو می‌شود.</li>
  <li><strong>اعلان شناور اختصاصی (Floating Mini-Toast):</strong> یک اعلان کوچک، راست‌به‌چپ و غیرمزاحم در گوشه پایین-راست صفحه (با گوشه‌های گرد DWM و بدون گرفتن فوکوس پنجره فعال از طریق <code>WS_EX_NOACTIVATE</code>) پس از هر تغییر نمایش داده می‌شود. این اعلان حتی اگر نوتیفیکیشن‌های سیستمی ویندوز خاموش باشند (<code>ToastEnabled = 0</code>) به‌درستی کار می‌کند.</li>
  <li><strong>هماهنگی بین‌فرآیندی (IPC):</strong> اجرای شورتکات مستقل (<code>--toggle</code>) پس از تایید UAC، نتیجه را از طریق <code>EventWaitHandle</code> و فایل رویداد محلی به آیکون در حال اجرا در نوار وظیفه اطلاع می‌دهد تا آیکون و اعلان فوراً به‌روز شوند؛ و اگر آیکون در پس‌زمینه باز نباشد، خودِ شورتکات اعلان را نمایش می‌دهد.</li>
  <li><strong>پایش کم‌مصرف و سازگاری کامل با بوت ویندوز:</strong> برای کاهش مصرف منابع در حالت آماده، وضعیت لحظه‌ای با <code>NetworkChange</code> و API داخلی دات‌نت بدون اجرای مداوم فرآیند خارجی بررسی می‌شود. همچنین هنگام شروع ویندوز منتظر آماده شدن نوار وظیفه (<code>Shell_TrayWnd</code>) می‌ماند و پیام <code>TaskbarCreated</code> را پشتیبانی می‌کند.</li>
  <li><strong>منوی کلیک راست کامل (RTL):</strong> شامل نمایش وضعیت اتصال، سوئیچ مستقیم به فقط <code>Wi-Fi</code> یا فقط <code>Ethernet</code>، بروزرسانی دستی، ساخت شورتکات روی دسکتاپ، و فعال/غیرفعال‌سازی اجرای خودکار با ویندوز.</li>
  <li><strong>مدیریت استاندارد Startup ویندوز:</strong> ثبت در کلید رجیستری <code>HKCU\Software\Microsoft\Windows\CurrentVersion\Run</code> و همگام‌سازی با <code>StartupApproved\Run</code>؛ به همین دلیل مستقیماً در <strong>Task Manager → Startup apps</strong> و <strong>Settings → Apps → Startup</strong> قابل مشاهده و مدیریت است.</li>
  <li><strong>کامپایل تک‌فایل بدون ابزار جانبی:</strong> پروژه طوری نوشته شده که بدون نیاز به نصب .NET SDK یا دانلود هیچ پکیج NuGet، مستقیماً با کامپایلر داخلی ویندوز (<code>csc.exe</code> / .NET Framework 4.8) به یک فایل اجرایی سبک حدود ۶۶ کیلوبایتی تبدیل می‌شود.</li>
</ul>

---

<h2 dir="rtl">پیش‌نیازها</h2>

<ul dir="rtl">
  <li>سیستم‌عامل <strong>Windows 10</strong> یا <strong>Windows 11</strong> (نسخه ۶۴ بیتی).</li>
  <li><strong>.NET Framework 4.8</strong> و <strong>PowerShell</strong> (به‌صورت پیش‌فرض روی ویندوز ۱۰ و ۱۱ نصب هستند و نیازی به نصب ابزار اضافه نیست).</li>
  <li>دسترسی <strong>Administrator</strong> روی حساب کاربری ویندوز برای تایید پنجره UAC هنگام تغییر وضعیت کارت شبکه.</li>
</ul>

---

<h2 dir="rtl">راهنمای نصب و راه‌اندازی (گام‌به‌گام)</h2>

<h3 dir="rtl">۱. دریافت کد منبع</h3>

<p dir="rtl">مخزن را کلون کنید (یا فایل ZIP آن را از GitHub دانلود و اکسترکت کنید):</p>

```powershell
git clone https://github.com/hshra-1370/local-network-switcher.git
cd local-network-switcher
```

<h3 dir="rtl">۲. ساخت (Build) برنامه و تست‌ها</h3>

<p dir="rtl">اسکریپت <code>build.ps1</code> برنامه و تست‌های واحد را با کامپایلر داخلی ویندوز کامپایل کرده و فایل اجرایی به همراه شورتکات‌های آماده را در پوشه <code>dist\</code> می‌سازد:</p>

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

<p dir="rtl">پس از اتمام بیلد، فایل‌های زیر در پوشه <code>dist\</code> ساخته می‌شوند:</p>

<ul dir="rtl">
  <li><code>dist\NetSwitch.exe</code> — فایل اجرایی اصلی برنامه (برای آیکون کنار ساعت و دستورات خط فرمان).</li>
  <li><code>dist\NetSwitch Tray.lnk</code> — شورتکات اجرای آیکون کنار ساعت.</li>
  <li><code>dist\NetSwitch Toggle.lnk</code> — شورتکات تعویض سریع (مناسب برای کپی روی دسکتاپ یا پین کردن به Taskbar).</li>
  <li><code>dist\config.json</code> — فایل تنظیمات نام آداپتورها و مدت‌زمان اعلان.</li>
  <li><code>dist\Assets\NetSwitch.ico</code> — آیکون برنامه.</li>
</ul>

<h3 dir="rtl">۳. بررسی و تنظیم نام آداپتورهای شبکه (در صورت نیاز)</h3>

<p dir="rtl">نام پیش‌فرض کارت‌های شبکه در فایل <code>dist\config.json</code> برابر با <code>Wi-Fi</code> و <code>Ethernet</code> است. برای اطمینان از تطابق با نام دقیق آداپتورهای سیستم خودتان دستور زیر را اجرا کنید:</p>

```powershell
netsh interface show interface
```

<p dir="rtl">یا وضعیت تشخیص‌داده‌شده توسط برنامه را ببینید:</p>

```powershell
.\dist\NetSwitch.exe --status
```

<p dir="rtl">اگر نام کارت شبکه سیستم شما متفاوت بود (مثلاً <code>Ethernet 2</code> یا <code>Wi-Fi 2</code>)، فایل <code>dist\config.json</code> را ویرایش کنید:</p>

```json
{
  "WifiAdapterName": "Wi-Fi",
  "EthernetAdapterName": "Ethernet",
  "ToastDurationMs": 2600,
  "ShowNotifications": true
}
```

<h3 dir="rtl">۴. اجرای برنامه و فعال‌سازی در Startup ویندوز</h3>

<p dir="rtl">برای باز شدن آیکون کنار ساعت، فایل <code>dist\NetSwitch.exe</code> (یا <code>dist\NetSwitch Tray.lnk</code>) را اجرا کنید.</p>

<p dir="rtl">برای اینکه برنامه همیشه هم‌زمان با روشن شدن ویندوز به‌صورت خودکار اجرا شود، یکی از دو روش زیر را انجام دهید:</p>

<ul dir="rtl">
  <li><strong>از داخل برنامه:</strong> روی آیکون NetSwitch کنار ساعت کلیک راست کرده و گزینه <strong>«اجرای خودکار با ویندوز»</strong> را بزنید.</li>
  <li><strong>از خط فرمان:</strong> دستور زیر را اجرا کنید:</li>
</ul>

```powershell
.\dist\NetSwitch.exe --enable-startup
```

<p dir="rtl">برای غیرفعال کردن اجرای خودکار نیز می‌توانید تیک همین گزینه را در منوی کلیک راست بردارید یا دستور <code>.\dist\NetSwitch.exe --disable-startup</code> را اجرا کنید.</p>

<h3 dir="rtl">۵. قرار دادن شورتکات روی دسکتاپ یا Taskbar</h3>

<ul dir="rtl">
  <li>از منوی کلیک راست آیکون کنار ساعت، گزینه <strong>«ایجاد شورتکات روی دسکتاپ»</strong> را بزنید تا شورتکات <code>NetSwitch Toggle.lnk</code> روی دسکتاپ شما ساخته شود.</li>
  <li>یا فایل <code>dist\NetSwitch Toggle.lnk</code> را مستقیماً به دسکتاپ کپی کنید یا روی نوار وظیفه (Taskbar) پین کنید.</li>
</ul>

---

<h2 dir="rtl">دستورات خط فرمان (CLI)</h2>

<ul dir="rtl">
  <li><code>NetSwitch.exe</code> — اجرای برنامه در نوار وظیفه (System Tray) با محافظت تک‌اجرایی (Single Instance).</li>
  <li><code>NetSwitch.exe --toggle</code> (یا <code>-t</code>) — تغییر وضعیت بین وای‌فای و اینترنت سیمی (با پنجره تایید UAC).</li>
  <li><code>NetSwitch.exe --wifi</code> (یا <code>-w</code>) — فعال کردن فقط <code>Wi-Fi</code> و غیرفعال کردن <code>Ethernet</code>.</li>
  <li><code>NetSwitch.exe --ethernet</code> (یا <code>--wired</code> یا <code>-e</code>) — فعال کردن فقط <code>Ethernet</code> و غیرفعال کردن <code>Wi-Fi</code>.</li>
  <li><code>NetSwitch.exe --status</code> (یا <code>-s</code>) — نمایش وضعیت فعلی آداپتورهای شبکه در خروجی.</li>
  <li><code>NetSwitch.exe --enable-startup</code> — ثبت برنامه در Startup ویندوز.</li>
  <li><code>NetSwitch.exe --disable-startup</code> — حذف برنامه از Startup ویندوز.</li>
  <li><code>NetSwitch.exe --help</code> (یا <code>-h</code>) — نمایش راهنمای دستورات.</li>
</ul>

---

<h2 dir="rtl">اجرای تست‌های واحد (Unit Tests)</h2>

<p dir="rtl">پس از اجرای <code>build.ps1</code>، فایل تست کامپایل‌شده در مسیر <code>tests\bin\NetSwitch.Tests.exe</code> قرار دارد. برای اجرای ۱۲ تست خودکار (پارس خروجی <code>netsh</code>، تشخیص وضعیت‌ها، ترتیب ایمن Enable پیش از Disable، پارس آرگومان‌ها، تنظیمات، آیکون‌ها و وضعیت رجیستری Startup):</p>

```powershell
.\tests\bin\NetSwitch.Tests.exe
```

---

<h2 dir="rtl">ساختار پروژه</h2>

<ul dir="rtl">
  <li><code>build.ps1</code> — اسکریپت بیلد خودکار برنامه، تست‌ها و ساخت شورتکات‌های خروجی.</li>
  <li><code>src\NetSwitch\Program.cs</code> — نقطه ورود برنامه، مدیریت فلگ‌های خط فرمان و قفل تک‌اجرایی نوار وظیفه.</li>
  <li><code>src\NetSwitch\NetworkManager.cs</code> — پارس جدول خروجی <code>netsh</code>، تشخیص وضعیت آداپتورها و اجرای امن سوئیچ.</li>
  <li><code>src\NetSwitch\TrayApplicationContext.cs</code> — مدیریت آیکون کنار ساعت، منوی کلیک راست RTL و واکنش به تغییرات شبکه.</li>
  <li><code>src\NetSwitch\ToastForm.cs</code> — پنجره اعلان شناور RTL بدون گرفتن فوکوس کاربر.</li>
  <li><code>src\NetSwitch\IconFactory.cs</code> — ترسیم برداری آیکون‌های رنگی وضعیت با <code>GDI+</code>.</li>
  <li><code>src\NetSwitch\ElevationHelper.cs</code> — بررسی دسترسی مدیر و اجرای خودکار درخواست تایید UAC.</li>
  <li><code>src\NetSwitch\IpcHelper.cs</code> — ارسال رویداد و پیام آخرین تغییر بین فرآیند Admin و آیکون کنار ساعت.</li>
  <li><code>src\NetSwitch\ShortcutHelper.cs</code> — مدیریت شورتکات‌های <code>.lnk</code> و کلیدهای رجیستری Startup ویندوز.</li>
  <li><code>src\NetSwitch\AppConfig.cs</code> — خواندن، نرمال‌سازی و ذخیره فایل <code>config.json</code>.</li>
  <li><code>src\NetSwitch\Assets\</code> — آیکون <code>NetSwitch.ico</code> و فایل <code>app.manifest</code> با تنظیم <code>PerMonitorV2</code> و <code>asInvoker</code>.</li>
  <li><code>tests\NetSwitch.Tests\Program.cs</code> — مجموعه تست‌های واحد مستقل از شبکه واقعی.</li>
</ul>

---

<h2 dir="rtl">مجوز و مشارکت (License & Contributing)</h2>

<p dir="rtl">این پروژه کاملاً <strong>متن‌باز (Open Source)</strong> است و تحت مجوز <a href="LICENSE">MIT License</a> منتشر شده است. می‌توانید مخزن را Fork کنید، Issue ثبت کنید یا Pull Request ارسال نمایید.</p>

</div>
