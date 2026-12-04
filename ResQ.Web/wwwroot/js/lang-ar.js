// Arabic texts for the JavaScript parts (loaded only when the site is in Arabic).
window.resq.dict = Object.assign(window.resq.dict || {}, {
    'Resolved': 'تم الحل', 'Not resolved': 'لم يُحل', 'Active': 'نشطة', 'Completed': 'مكتملة', 'Open': 'فتح', 'No priority': 'بدون أولوية',
    'Critical': 'حرجة', 'High': 'عالية', 'Medium': 'متوسطة', 'Low': 'منخفضة',
    'incident(s)': 'بلاغ', 'No notifications.': 'لا توجد إشعارات.', 'Searching…': 'جاري البحث…', 'No address found.': 'لم يتم العثور على عنوان.',
    'Coordinates': 'الإحداثيات', 'Write the title and details first.': 'اكتب العنوان والتفاصيل أولاً.', 'Asking the AI…': 'جاري سؤال الذكاء الاصطناعي…',
    'AI suggestion is not available now.': 'اقتراح الذكاء الاصطناعي غير متاح الآن.', 'Suggested': 'المقترح', 'confidence': 'ثقة', 'keyword rules': 'قواعد الكلمات',
    'You can change it.': 'تقدر تغيّره.', 'Write what happened (at least 3 letters).': 'اكتب وش صار (3 أحرف على الأقل).',
    'Write more details (at least 5 letters).': 'اكتب تفاصيل أكثر (5 أحرف على الأقل).', 'Choose the type of problem.': 'اختر نوع المشكلة.',
    'Choose the place on the map.': 'اختر المكان على الخريطة.', 'left to respond': 'متبقي للاستجابة', 'Late by': 'متأخر بـ',
    'd': 'يوم', 'h': 'س', 'min': 'د', 'The team location will appear here.': 'موقع الفريق بيظهر هنا.', 'Here': 'وصل',
    'the team has arrived': 'الفريق وصل', 'minutes away': 'دقيقة للوصول', 'Share my location': 'شارك موقعي', 'Stop sharing': 'أوقف المشاركة',
    'Stopped.': 'تم الإيقاف.', 'This browser cannot share the location.': 'هذا المتصفح ما يقدر يشارك الموقع.', 'Asking for permission…': 'جاري طلب الإذن…',
    'Sharing live. Accuracy about': 'مشاركة مباشرة. الدقة تقريباً', 'Location permission was refused.': 'تم رفض إذن الموقع.', 'Location not available.': 'الموقع غير متاح.',
    'Demo drive: step': 'تجربة القيادة: خطوة', 'of': 'من', 'Demo finished: the team arrived.': 'انتهت التجربة: الفريق وصل.',
    'Zoom in': 'تكبير', 'Zoom out': 'تصغير'
    ,'just now': 'الحين', 'min ago': 'د مضت', 'h ago': 'س مضت', 'days ago': 'يوم مضى', 'Quiet city: no reports in the last 30 days.': 'المدينة هادية: ما فيه بلاغات آخر 30 يوم.', 'Updated': 'آخر تحديث', 'Already reported nearby. Is it the same problem?': 'فيه بلاغ قريب منك. هل هي نفس المشكلة؟', 'Press Me too instead of sending a new report. More people = faster help.': 'اضغط "وأنا بعد" بدل بلاغ جديد. كل ما زاد الناس = مساعدة أسرع.', 'confirmed': 'أكدوا', 'Thank you! Your voice was added.': 'شكراً! صوتك انضاف.', 'The priority went up to': 'الأولوية ارتفعت إلى', 'Back to my reports': 'ارجع لبلاغاتي'
});
if (window.L && L.Control && L.Control.Zoom) Object.assign(L.Control.Zoom.prototype.options, { zoomInTitle: 'تكبير', zoomOutTitle: 'تصغير' });
