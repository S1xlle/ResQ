using System.Globalization;
using System.Text.RegularExpressions;

namespace ResQ.Web.Services;

// Arabic / English. The choice is saved in a cookie ("resq-lang").
// Only the UI language changes; numbers and dates keep the invariant format, so forms and coordinates still work.
public class Lang
{
    public const string Cookie = "resq-lang";

    public static bool IsArabic => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ar";

    // L["Send report"] -> "إرسال البلاغ" in Arabic, the same text in English.
    public string this[string? english] => T(english);

    public static string T(string? english)
    {
        if (string.IsNullOrEmpty(english) || !IsArabic) return english ?? "";
        if (Translations.Ar.TryGetValue(english.Trim(), out var ar)) return ar;
        foreach (var (pattern, replacement) in Translations.Patterns)
        {
            var m = Regex.Match(english, pattern);
            if (!m.Success) continue;
            // put the changing parts back, translated too ("Critical" -> "حرجة")
            return Regex.Replace(replacement, @"\$(\d)", g => { var n = int.Parse(g.Groups[1].Value); return n < m.Groups.Count ? T(m.Groups[n].Value) : g.Value; });
        }
        return english;
    }
}

public static class Translations
{
    // Messages with a changing part (reference numbers, counts).
    public static readonly (string Pattern, string Replacement)[] Patterns =
    {
        (@"^Report sent! Your reference number is (RSQ-[\w-]+)\.(.*)$", "تم إرسال البلاغ! رقم البلاغ: $1.$2"),
        (@"^(\d+) incident\(s\) · page (\d+) of (\d+)$", "$1 بلاغ · صفحة $2 من $3"),
        (@"^(\d+) entries · page (\d+) of (\d+)$", "$1 سجل · صفحة $2 من $3"),
        (@"^(\d+) open$", "$1 مفتوحة"),
        (@"^Step (\d) of 6$", "الخطوة $1 من 6"),
        // history lines and audit actions written by the API
        (@"^Priority set to (\w+) by the admin\.$", "حدد المدير الأولوية: $1."),
        (@"^Assigned to team (.+)\.$", "تم الإسناد إلى فريق $1."),
        (@"^Team (.+) acknowledged the assignment\.$", "فريق $1 استلم المهمة."),
        (@"^Assigned incident to team (.+)$", "أسند البلاغ إلى فريق $1"),
        (@"^Changed priority to (\w+)$", "غيّر الأولوية إلى $1"),
        (@"^Changed category to (.+)$", "غيّر النوع إلى $1"),
        (@"^Automatic alert: (.+)$", "تنبيه تلقائي: $1"),
        (@"^Reported incident (RSQ-[\w-]+)$", "أبلغ عن مشكلة $1"),
        (@"^(\d+) people confirmed this problem$", "$1 أشخاص أكدوا هذي المشكلة"),
        (@"^Community: (\d+) people confirmed this problem\. Priority raised to (\w+)\.$", "المجتمع: $1 أشخاص أكدوا المشكلة. ارتفعت الأولوية إلى $2."),
        (@"^Community raised priority to (\w+)$", "المجتمع رفع الأولوية إلى $1"),
        (@"^(\d+) people confirmed your report (RSQ-[\w-]+)\.$", "$1 أشخاص أكدوا بلاغك $2."),
        (@"^Based on (\d+) reports from the last 12 months\.$", "مبني على $1 بلاغ من آخر 12 شهر."),
        (@"^(\d+) reports$", "$1 بلاغات"),
        (@"^repeats every ~(\d+) days$", "تتكرر كل ~$1 يوم"),
        (@"^Progress: (.+)$", "تقدم: $1"),
        (@"^Completed: (.+)$", "اكتمل: $1"),
        (@"^Escalation level (\d)$", "مستوى التصعيد $1"),
    };

    public static readonly Dictionary<string, string> Ar = new()
    {
        // ---- menu and common ----
        ["ResQ"] = "ResQ", ["Menu"] = "القائمة", ["Dashboard"] = "لوحة التحكم", ["Incidents"] = "البلاغات", ["Reports"] = "التقارير",
        ["Map"] = "الخريطة", ["Manage"] = "الإدارة", ["Categories"] = "الأنواع", ["Teams & members"] = "الفرق والأعضاء", ["Users"] = "المستخدمون",
        ["Audit logs"] = "سجل العمليات", ["My assignments"] = "مهامي", ["Report an incident"] = "إرسال بلاغ", ["My reports"] = "بلاغاتي",
        ["Notifications"] = "الإشعارات", ["Mark all read"] = "تحديد الكل كمقروء", ["No notifications."] = "لا توجد إشعارات.",
        ["Profile"] = "الملف الشخصي", ["Change password"] = "تغيير كلمة المرور", ["Log out"] = "تسجيل الخروج", ["Log in"] = "تسجيل الدخول",
        ["Register"] = "إنشاء حساب", ["Save"] = "حفظ", ["Open"] = "فتح", ["Close"] = "إغلاق", ["Edit"] = "تعديل", ["Delete"] = "حذف",
        ["Search"] = "بحث", ["Filter"] = "تصفية", ["Clear"] = "مسح", ["Add"] = "إضافة", ["Remove"] = "إزالة", ["Create"] = "إنشاء",
        ["Back"] = "رجوع", ["Next"] = "التالي", ["Previous"] = "السابق", ["View all"] = "عرض الكل", ["View"] = "عرض", ["All"] = "الكل",
        ["From"] = "من", ["To"] = "إلى", ["Live"] = "مباشر", ["Upload"] = "رفع", ["Go home"] = "الصفحة الرئيسية",
        ["ResQ – AI-Powered Emergency Assistance & Community Response Platform"] = "ResQ – منصة الطوارئ والاستجابة المجتمعية بالذكاء الاصطناعي",

        // ---- home ----
        ["See it. Report it."] = "شفتها؟ بلّغ عنها.", ["it."] = "وخلّها علينا.",
        ["Report road damage, fires, floods and other problems in your community. We send the right team, and you follow every step."] = "بلّغ عن الطرق المتضررة والحرائق والفيضانات وأي مشكلة في منطقتك. نرسل الفريق المناسب، وتتابع كل خطوة.",
        ["Create an account"] = "إنشاء حساب", ["City skyline at sunset"] = "أفق المدينة وقت الغروب",
        ["Tell us what happened"] = "قل لنا شنو صار", ["Write a few words and choose the type. AI can suggest it for you."] = "اكتب كلمتين واختر النوع، والذكاء الاصطناعي يقدر يقترحه لك.",
        ["Show us where"] = "ورّنا وين", ["Click the map or search an address, and add a photo."] = "اضغط على الخريطة أو ابحث عن عنوان، وأضف صورة.",
        ["Follow it to the end"] = "تابعه للنهاية", ["Get a reference number and live updates until it is closed."] = "يوصلك رقم بلاغ وتحديثات مباشرة لين يُغلق.",
        ["What you can report"] = "شنو تقدر تبلّغ عنه", ["Choose a type to start a report."] = "اختر نوعاً لتبدأ البلاغ.",

        // ---- account ----
        ["Welcome back"] = "أهلاً بعودتك", ["Log in to continue."] = "سجّل الدخول للمتابعة.", ["No account?"] = "ما عندك حساب؟",
        ["Create your account"] = "أنشئ حسابك", ["It takes less than a minute."] = "ياخذ أقل من دقيقة.", ["Already registered?"] = "عندك حساب؟",
        ["Every report helps."] = "كل بلاغ يفرق.", ["Your community, safer together."] = "مجتمعك أأمن، معاً.", ["At least 8 characters."] = "8 أحرف على الأقل.",
        ["Email"] = "البريد الإلكتروني", ["Password"] = "كلمة المرور", ["Full name"] = "الاسم الكامل", ["Confirm password"] = "تأكيد كلمة المرور",
        ["Phone number"] = "رقم الجوال", ["Current password"] = "كلمة المرور الحالية", ["New password"] = "كلمة المرور الجديدة", ["Confirm new password"] = "تأكيد كلمة المرور الجديدة",
        ["My profile"] = "ملفي الشخصي", ["You are not allowed to open this page."] = "ما عندك صلاحية تفتح هالصفحة.",

        // ---- report form ----
        ["1. What happened"] = "1. شنو صار", ["2. Where"] = "2. وين", ["3. Photo and send"] = "3. الصورة والإرسال", ["3. Save"] = "3. حفظ",
        ["What happened?"] = "شنو صار؟", ["Details"] = "التفاصيل", ["Describe the problem"] = "صف المشكلة", ["e.g. Large pothole"] = "مثلاً: حفرة كبيرة",
        ["Type of problem"] = "نوع المشكلة", ["AI suggest"] = "اقتراح الذكاء الاصطناعي", ["Choose a category"] = "اختر النوع",
        ["Search an address, or click the map"] = "ابحث عن عنوان، أو اضغط على الخريطة", ["e.g. Qatar University"] = "مثلاً: جامعة قطر",
        ["Chosen place"] = "المكان المختار", ["Not chosen yet"] = "لم يتم الاختيار بعد", ["Add a photo (optional)"] = "أضف صورة (اختياري)",
        ["jpg, png or webp, up to 5 MB"] = "jpg أو png أو webp، حتى 5 ميجابايت", ["Send report"] = "إرسال البلاغ", ["Edit report"] = "تعديل البلاغ",
        ["Check your changes, then save. Photos are added on the report page."] = "راجع التعديلات ثم احفظ. الصور تنضاف من صفحة البلاغ.",
        ["You can edit or delete while the status is New."] = "تقدر تعدّل أو تحذف ما دامت الحالة جديد.",

        // ---- report pages ----
        ["Photos"] = "الصور", ["No photos."] = "لا توجد صور.", ["Status timeline"] = "مراحل البلاغ", ["No history yet."] = "لا يوجد سجل بعد.",
        ["History"] = "السجل", ["Help is on the way"] = "المساعدة في الطريق", ["Team on the way"] = "الفريق في الطريق", ["On the way"] = "في الطريق",
        ["minutes away"] = "دقيقة للوصول", ["the team has arrived"] = "وصل الفريق", ["Here"] = "وصل", ["Waiting for the team"] = "بانتظار الفريق",
        ["The team location will appear here."] = "موقع الفريق بيطلع هنا.", ["Share my location"] = "مشاركة موقعي", ["Stop sharing"] = "إيقاف المشاركة",
        ["Directions"] = "الاتجاهات", ["Demo: drive to the incident"] = "تجربة: القيادة إلى البلاغ",
        ["Your location is shared only while this page is open."] = "موقعك يتشارك بس وهالصفحة مفتوحة.",
        ["Open in OpenStreetMap"] = "فتح في OpenStreetMap",

        // ---- response time ----
        ["Response time set after review"] = "يتحدد وقت الاستجابة بعد المراجعة", ["No response needed"] = "لا يحتاج استجابة",
        ["Started on time"] = "بدأ في الوقت", ["Escalated"] = "تم التصعيد", ["Escalated twice"] = "تم التصعيد مرتين",
        ["Admins and the team were alerted automatically"] = "تم تنبيه المدراء والفريق تلقائياً",
        ["left to respond"] = "متبقية للاستجابة", ["Late by"] = "متأخر", ["min"] = "د", ["d"] = "ي", ["h"] = "س",

        // ---- admin ----
        ["Command center"] = "مركز القيادة", ["What is happening in the city now."] = "شنو قاعد يصير في المدينة الحين.", ["Open the map"] = "فتح الخريطة",
        ["Total incidents"] = "كل البلاغات", ["New"] = "جديد", ["Under investigation"] = "قيد المتابعة", ["Pending"] = "بانتظار التنفيذ",
        ["Resolved"] = "تم الحل", ["Your impact"] = "أثرك", ["Snap to report"] = "صوّر وبلّغ", ["Type"] = "النوع", ["Upload a photo and the AI fills the report for you."] = "ارفع صورة، والذكاء الاصطناعي يعبّي البلاغ عنك.", ["Choose a photo"] = "اختر صورة", ["or fill it yourself"] = "أو عبّيه بنفسك", ["Fill it yourself"] = "عبّيه بنفسك", ["The AI could not read the photo now."] = "الذكاء الاصطناعي ما قدر يقرأ الصورة الحين. عبّي البلاغ بنفسك، والصورة انضافت.", ["We could not see a problem in this photo."] = "ما شفنا مشكلة واضحة في الصورة. عبّي البلاغ بنفسك، والصورة انضافت.", ["The AI is looking at your photo…"] = "الذكاء الاصطناعي يشوف صورتك…", ["Filled by AI"] = "عبّاه الذكاء الاصطناعي", ["Danger level"] = "درجة الخطر", ["Check it. You can change anything."] = "راجعه، وتقدر تغيّر أي شي.", ["Stay safe"] = "انتبه لسلامتك", ["The photo must be 5 MB or less."] = "حجم الصورة لازم يكون 5 ميغا أو أقل.", ["Choose a photo."] = "اختر صورة.", ["Only jpg, png or webp photos are allowed."] = "مسموح بس صور jpg أو png أو webp.", ["Reports sent"] = "بلاغ أرسلتها", ["Solved"] = "انحلت", ["Waiting"] = "بالانتظار", ["Being worked on"] = "جاري العمل عليها", ["People who said Me too"] = "ناس قالوا «وأنا بعد»", ["Average time to solve"] = "متوسط وقت الحل", ["Still open"] = "لسا مفتوحة", ["days"] = "يوم", ["High priority"] = "أولوية عالية", ["Late (response time passed)"] = "متأخرة (فات وقت الاستجابة)", ["Response teams"] = "فرق الاستجابة",
        ["Recent incidents"] = "آخر البلاغات", ["Recent activity"] = "آخر العمليات", ["Incidents by type"] = "البلاغات حسب النوع",
        ["No incidents yet."] = "لا توجد بلاغات بعد.", ["No activity yet."] = "لا توجد عمليات بعد.", ["System"] = "النظام",
        ["Word or reference"] = "كلمة أو رقم بلاغ", ["Reference"] = "الرقم", ["Title"] = "العنوان", ["Category"] = "النوع", ["Priority"] = "الأولوية",
        ["Status"] = "الحالة", ["Response"] = "الاستجابة", ["Reporter"] = "المبلّغ", ["Reported"] = "تاريخ البلاغ", ["Review"] = "مراجعة",
        ["No incidents match these filters."] = "لا توجد بلاغات بهالتصفية.", ["Showing:"] = "المعروض:",
        ["AI analysis"] = "تحليل الذكاء الاصطناعي", ["Run again"] = "إعادة التحليل", ["Suggested category"] = "النوع المقترح", ["Suggested priority"] = "الأولوية المقترحة",
        ["Department"] = "القسم", ["Summary"] = "الملخص", ["No analysis yet (it runs automatically a few seconds after submission)."] = "لا يوجد تحليل بعد (يشتغل تلقائياً بعد ثواني من الإرسال).",
        ["AI results are suggestions only. Confidence is an estimate, not a guarantee – you decide."] = "نتائج الذكاء الاصطناعي اقتراحات فقط. نسبة الثقة تقدير وليست ضماناً، والقرار لك.",
        ["Possible duplicates"] = "بلاغات مشابهة", ["Possible duplicate"] = "احتمال تكرار", ["No similar report nearby in the last 48 hours."] = "لا يوجد بلاغ مشابه قريب خلال آخر 48 ساعة.",
        ["Distance"] = "المسافة", ["Similarity"] = "التشابه", ["Score"] = "الدرجة", ["For manual review only – nothing is merged automatically."] = "للمراجعة اليدوية فقط، لا يتم دمج أي شيء تلقائياً.",
        ["Decision"] = "القرار", ["Note (optional)"] = "ملاحظة (اختياري)", ["Approve"] = "موافقة", ["Reason (required)"] = "السبب (مطلوب)", ["Reject"] = "رفض",
        ["Nearest teams"] = "أقرب الفرق", ["right department, then closest"] = "القسم المناسب، ثم الأقرب", ["Best match"] = "الأنسب", ["to arrive"] = "للوصول",
        ["Assign"] = "إسناد", ["No teams yet."] = "لا توجد فرق بعد.", ["Create a team"] = "إنشاء فريق", ["Set stations"] = "تحديد المراكز",
        ["Teams without a station or live GPS appear last."] = "الفرق بدون مركز أو موقع مباشر تظهر في الأخير.",
        ["Override"] = "تعديل القرار", ["Delete incident"] = "حذف البلاغ", ["No decision needed now (status: "] = "لا يحتاج قرار الحين (الحالة: ",
        ["Add a category"] = "إضافة نوع", ["Name"] = "الاسم", ["Description"] = "الوصف", ["Active"] = "مفعّل", ["Hidden"] = "مخفي",
        ["Members"] = "الأعضاء", ["No members."] = "لا يوجد أعضاء.", ["Add a member (ResponseTeam users)"] = "إضافة عضو (مستخدمو الفرق)", ["Edit team"] = "تعديل الفريق",
        ["Team name"] = "اسم الفريق", ["Station (for the nearest team)"] = "المركز (لاختيار أقرب فريق)", ["Station:"] = "المركز:", ["Station: none"] = "المركز: لا يوجد",
        ["not set"] = "غير محدد", ["Available"] = "متاح", ["Busy"] = "مشغول", ["Click to change"] = "اضغط للتغيير", ["No teams yet. Create the first one."] = "لا توجد فرق بعد. أنشئ أول فريق.",
        ["Role"] = "الدور", ["Joined"] = "تاريخ الانضمام", ["Deactivated"] = "موقوف", ["Deactivate"] = "إيقاف", ["Activate"] = "تفعيل",
        ["When"] = "الوقت", ["Who"] = "من", ["Action"] = "العملية", ["Item"] = "العنصر",
        ["What is reported, where, and how fast it is solved."] = "شنو ينبلّغ عنه، ووين، وبأي سرعة ينحل.", ["Export CSV"] = "تصدير CSV",
        ["Incidents over time"] = "البلاغات عبر الزمن", ["Daily"] = "يومي", ["Weekly"] = "أسبوعي", ["Monthly"] = "شهري", ["Resolved and unresolved"] = "المحلول وغير المحلول",
        ["By category"] = "حسب النوع", ["By priority"] = "حسب الأولوية", ["By location"] = "حسب المكان", ["Team workload"] = "ضغط عمل الفرق",
        ["Not resolved yet"] = "لم تُحل بعد", ["Average resolution time"] = "متوسط وقت الحل", ["None"] = "لا يوجد", ["Not resolved"] = "غير محلول", ["Completed"] = "مكتمل",

        // ---- team ----
        ["Next step"] = "الخطوة التالية", ["Confirm that your team received this assignment."] = "أكّد إن فريقك استلم المهمة.", ["Acknowledge"] = "تأكيد الاستلام",
        ["Progress note"] = "ملاحظة التقدم", ["e.g. Team arrived, closing the lane"] = "مثلاً: وصل الفريق ويقفل المسار", ["Add progress"] = "إضافة تقدم",
        ["Completion note"] = "ملاحظة الإنجاز", ["e.g. Pothole filled"] = "مثلاً: تم ردم الحفرة", ["Complete"] = "إنهاء",
        ["Add a progress note to start the work. Then you can complete it."] = "أضف ملاحظة تقدم لتبدأ العمل، وبعدها تقدر تنهيه.",
        ["Completed. The admin will close the incident."] = "تم الإنجاز. المدير بيغلق البلاغ.", ["Upload progress / completion photo"] = "رفع صورة التقدم / الإنجاز",
        ["No open work right now."] = "ما في مهام مفتوحة الحين.", ["No assignments yet"] = "لا توجد مهام بعد",

        // ---- data from the API ----
        ["UnderReview"] = "قيد المراجعة", ["Approved"] = "تمت الموافقة", ["Rejected"] = "مرفوض", ["Assigned"] = "تم الإسناد", ["InProgress"] = "قيد التنفيذ",
        ["Closed"] = "مغلق", ["Cancelled"] = "ملغي", ["Acknowledged"] = "تم الاستلام",
        ["Low"] = "منخفضة", ["Medium"] = "متوسطة", ["High"] = "عالية", ["Critical"] = "حرجة", ["No priority"] = "بدون أولوية", ["Not set"] = "غير محددة",
        ["Road Damage"] = "أضرار الطرق", ["Electrical Hazards"] = "مخاطر كهربائية", ["Fire or Smoke"] = "حريق أو دخان", ["Flooding"] = "فيضانات",
        ["Infrastructure Damage"] = "أضرار البنية التحتية", ["Environmental Issues"] = "مشاكل بيئية", ["Public Safety Concerns"] = "مخاوف السلامة العامة", ["Other"] = "أخرى",
        ["Civil Defense"] = "الدفاع المدني", ["Drainage and Water"] = "الصرف والمياه", ["Roads and Transport"] = "الطرق والمواصلات", ["Electricity"] = "الكهرباء",
        ["Public Works"] = "الأشغال العامة", ["Environment"] = "البيئة", ["Police"] = "الشرطة", ["Municipality"] = "البلدية",
        ["Admin"] = "مدير", ["Citizen"] = "مواطن", ["ResponseTeam"] = "فريق استجابة",
        ["Doha Corniche"] = "كورنيش الدوحة", ["West Bay"] = "الخليج الغربي", ["Lusail"] = "لوسيل", ["Qatar University"] = "جامعة قطر",
        ["Education City"] = "المدينة التعليمية", ["Al Rayyan"] = "الريان", ["Al Wakrah"] = "الوكرة", ["Al Khor"] = "الخور",

        // ---- messages after an action ----
        ["Incident approved."] = "تمت الموافقة على البلاغ.", ["Incident rejected."] = "تم رفض البلاغ.", ["Incident closed."] = "تم إغلاق البلاغ.",
        ["Priority changed."] = "تم تغيير الأولوية.", ["Category changed."] = "تم تغيير النوع.", ["Team assigned."] = "تم إسناد الفريق.",
        ["AI analysis finished."] = "انتهى تحليل الذكاء الاصطناعي.", ["Incident deleted."] = "تم حذف البلاغ.", ["Category saved."] = "تم حفظ النوع.",
        ["Category deactivated."] = "تم إخفاء النوع.", ["Team saved."] = "تم حفظ الفريق.", ["Member added."] = "تمت إضافة العضو.", ["Member removed."] = "تمت إزالة العضو.",
        ["Availability changed."] = "تم تغيير التوفر.", ["User activated."] = "تم تفعيل المستخدم.", ["User deactivated."] = "تم إيقاف المستخدم.",
        ["Assignment acknowledged."] = "تم تأكيد الاستلام.", ["Progress saved."] = "تم حفظ التقدم.", ["Work completed. Thank you!"] = "تم إنجاز العمل. شكراً!",
        ["Photo uploaded."] = "تم رفع الصورة.", ["Choose a photo first."] = "اختر صورة أولاً.", ["Report updated."] = "تم تحديث البلاغ.", ["Report deleted."] = "تم حذف البلاغ.",
        ["Profile saved."] = "تم حفظ الملف.", ["Password changed."] = "تم تغيير كلمة المرور.", ["Welcome to ResQ! Your account is ready."] = "أهلاً بك في ResQ! حسابك جاهز.",
        ["Wrong email or password."] = "البريد أو كلمة المرور غير صحيحة.", ["This account is deactivated."] = "هذا الحساب موقوف.",
        ["The ResQ API is not running. Start ResQ.API and try again."] = "خادم ResQ غير شغال. شغّل ResQ.API وحاول مرة ثانية.",
        ["Assignment not found."] = "المهمة غير موجودة.", ["Not found."] = "غير موجود.",
        // ---- added: data words ----
        ["busy"] = "مشغول",
        ["km"] = "كم",
        ["live GPS"] = "موقع مباشر",
        ["no location"] = "بدون موقع",
        ["no members"] = "بدون أعضاء",
        ["station"] = "المحطة",
        ["reported by"] = "أبلغ عنه",
        ["confidence"] = "ثقة",
        ["No decision needed now (status:"] = "لا يحتاج قرار الآن (الحالة:",
        ["Photo and send"] = "الصورة والإرسال",
        ["Incident reported."] = "تم الإبلاغ عن الحادث.",
        ["Incident approved by the admin."] = "وافق المدير على البلاغ.",
        ["Incident closed by the admin."] = "أغلق المدير البلاغ.",
        ["Incident rejected by the admin."] = "رفض المدير البلاغ.",
        ["Progress"] = "تقدم",
        ["Incident"] = "بلاغ",
        ["IncidentAssignment"] = "مهمة",
        ["User"] = "مستخدم",
        ["IncidentImage"] = "صورة",
        ["Deleted incident"] = "حذف بلاغ",
        ["Closed incident"] = "أغلق بلاغ",
        ["Completed assignment"] = "أنجز مهمة",
        ["Uploaded image"] = "رفع صورة",
        ["Added progress note"] = "أضاف ملاحظة تقدم",
        ["Acknowledged assignment"] = "استلم مهمة",
        ["Approved incident"] = "وافق على بلاغ",
        ["Rejected incident"] = "رفض بلاغ",
        ["Edited incident"] = "عدّل بلاغ",
        ["Created incident"] = "أنشأ بلاغ",
        ["Escalation level"] = "مستوى التصعيد",
        ["Potholes, cracks and damaged roads"] = "حفر وتشققات وطرق متضررة",
        ["Fallen poles, exposed wires"] = "أعمدة ساقطة وأسلاك مكشوفة",
        ["Fire or smoke reports"] = "بلاغات حريق أو دخان",
        ["Water accumulation and flooding"] = "تجمع مياه وفيضانات",
        ["Damaged public buildings and facilities"] = "مبانٍ ومرافق عامة متضررة",
        ["Waste, pollution, fallen trees"] = "نفايات وتلوث وأشجار ساقطة",
        ["Unsafe places or situations"] = "أماكن أو مواقف غير آمنة",
        ["Other community problems"] = "مشاكل مجتمعية أخرى",
        ["Welcome"] = "أهلاً",
        ["All categories"] = "كل الأنواع",
        ["All priorities"] = "كل الأولويات",
        ["All statuses"] = "كل الحالات",
        ["Follow every report until it is closed."] = "تابع كل بلاغ لين يتسكّر.",
        ["Incidents map"] = "خريطة البلاغات",
        ["No reports yet"] = "ما فيه بلاغات بعد",
        ["When you report a problem, it appears here."] = "لما تبلّغ عن مشكلة، بتظهر هنا.",
        ["reported"] = "تاريخ البلاغ",
        // ---- community features ----
        ["City pulse"] = "نبض المدينة",
        ["Forecast"] = "التنبؤ",
        ["Hot spots"] = "المناطق الساخنة",
        ["How it works: the city is cut into 500 m squares. Each report adds risk: more serious = more, recent = more, confirmed by people = more. Old reports slowly count less."] = "طريقة العمل: المدينة مقسمة مربعات 500 متر. كل بلاغ يزيد الخطر: الأخطر يزيد أكثر، والأحدث يزيد أكثر، واللي أكده الناس يزيد أكثر. البلاغات القديمة يقل وزنها مع الوقت.",
        ["LIVE"] = "مباشر",
        ["Loading…"] = "جاري التحميل…",
        ["Next expected"] = "المتوقع القادم",
        ["Not enough data yet."] = "ما فيه بيانات كافية بعد.",
        ["Rising problems (last 30 days)"] = "مشاكل في ازدياد (آخر 30 يوم)",
        ["Risk forecast"] = "التنبؤ بالمخاطر",
        ["What people are reporting around you, right now."] = "وش يبلّغ عنه الناس حولك، الحين.",
        ["Where the next problems will likely happen, learned from past reports. Send teams before people get hurt."] = "وين بتصير المشاكل الجاية غالباً، متعلّم من البلاغات السابقة. أرسل الفرق قبل لا أحد يتأذى.",
        ["avg. response (min)"] = "متوسط الاستجابة (د)",
        ["reported today"] = "بلاغ اليوم",
        ["solved this week"] = "انحل هالأسبوع",
        ["teams on duty"] = "فريق مناوب",
        ["this week"] = "هالأسبوع",
        ["Me too"] = "وأنا بعد",
        ["Confirmed"] = "تم التأكيد",
        ["This is your own report."] = "هذا بلاغك أنت.",
        ["This problem is already finished."] = "هذي المشكلة خلصت.",
        ["You already confirmed this problem."] = "أكدت هذي المشكلة من قبل.",
        ["Confirmed incident (Me too)"] = "أكد بلاغ (وأنا بعد)",
        ["Community"] = "المجتمع",
        ["incidents"] = "بلاغ",
        ["solved"] = "انحل",
        ["vs last week"] = "مقارنة بالأسبوع اللي قبل",
        ["from report to closed"] = "من البلاغ لين يتسكّر",
        ["In progress now"] = "شغالين عليها",
        ["Every report in the city, in one place."] = "كل بلاغات المدينة في مكان واحد.",
        ["In progress"] = "قيد التنفيذ",
        ["Urgent"] = "عاجلة",
        ["Late"] = "متأخرة",
        ["Done"] = "خلصت",
        ["Pages"] = "الصفحات",
        ["Who did what, and when."] = "مين سوى شنو، ومتى.",
        ["Types of problems people can report."] = "أنواع المشاكل اللي يقدر الناس يبلغون عنها.",
        ["Teams, stations and members."] = "الفرق ومحطاتها وأعضاؤها.",
        ["Everyone who uses ResQ."] = "كل اللي يستخدمون ResQ.",
        ["Three short steps. Help comes faster."] = "ثلاث خطوات قصيرة. والمساعدة توصل أسرع.",
        ["You can change it while it is New."] = "تقدر تعدله وهو جديد.",
        ["Team"] = "فريق",
        ["AI-Powered Emergency Assistance & Community Response Platform"] = "منصة الطوارئ والاستجابة المجتمعية بالذكاء الاصطناعي",
        ["Live tracking"] = "تتبع مباشر",
        ["Made in Qatar"] = "صُنع في قطر",
        ["See it. Report it. ResQ it."] = "شفتها؟ بلّغ عنها. وخلّها علينا.",
    };
}
