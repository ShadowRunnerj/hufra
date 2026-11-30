using System.Windows;
using System.Windows.Controls;

namespace Hufra.App.Views
{
    /// <summary>صفحة أوامر البوت: تعرض فقط ما هو موجود فعلاً حالياً. أوامر السلاش وأزرار التشغيل تنتظر البوت المستضاف.</summary>
    public class BotCommandsView : UserControl
    {
        public BotCommandsView()
        {
            FlowDirection = FlowDirection.RightToLeft;
            var root = new StackPanel();
            root.Children.Add(Ui.Label("⚙ أوامر البوت", 20, true));
            root.Children.Add(Ui.Label("حُفرة حالياً تنفّذ الأوامر من داخل التطبيق (الشات + «سيرفراتي») عبر البوت، بعد موافقتك. هذي الأوامر المتاحة فعلاً:", 13));

            string[,] cmds =
            {
                { "إنشاء رومات / فئات", "اكتب «سوّ روم X» أو «سوّ فئة X» أو من «سيرفراتي ← الرومات»." },
                { "إنشاء رتب", "اكتب «سوّ رتبة X لون أحمر» أو من «سيرفراتي ← الرتب». لا يمكن منح Administrator." },
                { "قوالب سيرفر جاهزة", "اطلب «سوّ لي سيرفر متجر / ماينكرافت / رول بلاي …» وتظهر لك الخطة قبل التنفيذ." },
                { "حذف رومات / رتب", "من الشات أو «سيرفراتي»، ويطلب تأكيدك دائماً." },
                { "حظر / طرد / كتم", "من «سيرفراتي ← الإشراف». الكتم بمدة، وفك الكتم." },
                { "إعطاء / سحب رتبة لعضو", "من «سيرفراتي ← الإشراف»." },
                { "إعلانات Embed", "من «سيرفراتي ← الإعلانات»: عنوان ووصف وصورة ولون." },
            };
            for (int i = 0; i < cmds.GetLength(0); i++)
            {
                var p = new StackPanel();
                p.Children.Add(Ui.Label("✅ " + cmds[i, 0], 14, true));
                p.Children.Add(Ui.Label(cmds[i, 1], 12));
                root.Children.Add(Ui.Card(p));
            }

            var soon = new StackPanel();
            soon.Children.Add(Ui.Label("⏳ قريباً (تحتاج بوت مستضاف يعمل 24 ساعة)", 14, true));
            soon.Children.Add(Ui.Label("أوامر السلاش (/)، تشغيل وإيقاف كل أمر، تحديد الرتب المسموح لها، التذاكر بأزرار، الترحيب التلقائي، الحماية، اللوق، الاقتراحات بأزرار، جدولة الإعلانات. هذي لا تظهر هنا كأزرار شغّالة حتى تعمل فعلاً.", 12));
            root.Children.Add(Ui.Card(soon));

            Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root };
        }
    }
}
