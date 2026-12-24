using System.Windows;
using System.Windows.Controls;
using static Vstan.Lang;
using static Vstan.Ui;
namespace Vstan {
internal sealed partial class Shell {
    const int TopicHelp=0,TopicDesk=1,TopicWalk=2,TopicWorse=3,TopicCamera=4,TopicSources=5;
    void OpenTopic(int i){topic=i;Go(Page.Guide);}
    FrameworkElement Guide(){
        string[] labels={Tr("When to get help"),Tr("Workplace"),Tr("Walking and bags"),Tr("If it got worse"),Tr("How the camera works"),Tr("Sources and licences")};
        var choices=V();
        for(int i=0;i<labels.Length;i++){
            int t=i;var chosen=i==topic;
            var b=Act(labels[i],()=>OpenTopic(t),chosen?i==TopicHelp?Rose:Pale:Trans,chosen?i==TopicHelp?Red:Blue:Sub,11,11,14);
            b.HorizontalContentAlignment=HorizontalAlignment.Left; choices.Children.Add(b.Gap(b:3));
        }
        var s=V(T(labels[topic],22,topic==TopicHelp?Red:Ink,true).Gap(b:6));
        void Head(string h,string txt,string col=Blue){s.Children.Add(T(h,16,col,true).Gap(t:12,b:4));s.Children.Add(T(txt,14.4,Ink));}
        void Note(string tit,string txt,bool alert=false)=>s.Children.Add(Banner(tit,txt,alert?Rose:Mint,alert?Red:Green).Gap(t:12));
        switch(topic){
          case TopicHelp:
            Note(Tr("Call the emergency services now"),Tr("One new sign from the list below is enough. Don’t wait until morning. Say when it started and where you are. Don’t drive yourself."),true);
            Head(Tr("Signs of an emergency"),Tr("• It has become hard to start urinating, you don’t feel your bladder filling or the urine flowing, or you can’t hold urine or stool.\n• Numbness between the legs, around the genitals or the anus, or a sudden change in sexual function.\n• A leg is suddenly or increasingly weak, the foot slaps the ground, or there is pain or numbness in both legs.\n• Chest pain along with the back pain.\n• The pain started after a serious injury."),Red);
            Head(Tr("You need a doctor today"),Tr("Back pain with a fever or chills, pain that is getting worse quickly, new weakness or numbness in a leg, or pain that keeps you from walking normally."),Orange);
            Head(Tr("When to make an appointment"),Tr("No improvement in 7–14 days, or the pain keeps coming back. Go sooner if it has become constant, if it wakes you at night, or if you are losing weight for no clear reason."));
            break;
          case TopicDesk:
            Head(Tr("Support and freedom to move"),Tr("Sit well back and lean on the backrest. Put your feet on the floor and move the keyboard and mouse closer. If it feels good, put a small rolled towel behind your lower back."));
            Head(Tr("No need to freeze in one position"),Tr("Change position often. If one position hurts, for example with your legs crossed, sit differently for now. Don’t keep your abdomen and back tense all the time."));
            Head(Tr("Breaks at work"),Tr("Stand up for 2–3 minutes every 30–45 minutes. A call or a long download is a good reason to walk around. If it starts to ache earlier, take the break earlier."));
            Note(Tr("How you feel matters more than the timer"),Tr("If standing up hurts, use the emergency exit. You can end a break at any moment."));
            s.Children.Add(Act(day.Desk?Tr("Workplace checked"):Tr("I’m sitting comfortably"),()=>{day.Desk=true;Save();Go(Page.Home);}).Align().Gap(t:18));break;
          case TopicWalk:
            Head(Tr("Walk calmly"),Tr("If walking eases the pain, keep your usual amount. In a flare-up start with 5–10 minutes several times a day. Don’t push through pain for 10,000 steps."));
            Head(Tr("Bending after a flare-up"),Tr("Do 3 shallow bends towards a table without any weight. Move your hips back and bend your knees a little. If it is easy, on another day take a litre of water from the table with both hands and walk with it for 30 seconds."));
            Head(Tr("How to carry things"),Tr("Hold them close to your body. Turn by moving your feet, not by twisting. Split the load, and get help with heavy things. After heavy work, skip the strength session."));
            Note(Tr("Check the next morning"),Tr("After two comfortable attempts, increase only one thing: the time or the weight. A sharp pain means stop."));
            s.Children.Add(Act(day.Walked?Tr("Walk recorded"):Tr("I’ve already been for a walk"),()=>{day.Walked=true;Save();Go(Page.Home);}).Align().Gap(t:18));break;
          case TopicWorse:
            Note(Tr("First check the warning signs"),Tr("New weakness, numbness or trouble urinating needs an urgent assessment. Open the page “When to get help”."),true);
            Head(Tr("A familiar local pain"),Tr("As a guide, a mild feeling of up to 3 out of 10 is acceptable if it does not grow and passes quickly. Stop if the pain is sharp, shoots into the leg or reaches 4 out of 10. Don’t provoke it again to test it."));
            Head(Tr("Worse the next morning"),Tr("Leave out the strength part for a day or two. Keep up comfortable walking and light tasks. When you feel back to normal, start again with about half the reps. If there is a new pain in the leg, contact a doctor."));
            Head(Tr("Warmth and movement"),Tr("Try a warm shower, or a heating pad wrapped in a cloth, for 10–15 minutes. Don’t fall asleep with it, and don’t use it on skin that has cream or gel on it. For now leave out crunches, sit-ups, leg raises and stretching through pain."));
            s.Children.Add(Quiet(Tr("When to get help"),()=>OpenTopic(TopicHelp)).Align().Gap(t:14));break;
          case TopicCamera:
            Head(Tr("Two positions"),Tr("Put the laptop on a stable surface. Open the camera shutter. Sit as you do at work, then stand up and step back so that your shoulders and hips are in the picture. It works best in even light with one person in the picture. Don’t move the camera after the calibration."));
            Head(Tr("Standing exercises"),Tr("Move facing the camera so that your shoulders and hips are visible. Some movements are shown from the side, but you don’t need to turn. If you sit down or leave the picture, the timer stops and later continues from the same place. Time in a bend counts once you straighten up."));
            Head(Tr("Exercises on the floor and with a chair"),Tr("First the camera confirms that you stood up. Then it turns off and the exercise runs on a timer. The voice counts and tells you when to change sides and when to rest. After the exercise the camera turns on again for the standing movements. The timed part is listed separately in the statistics. The app does not check whether you do the movement correctly."));
            Head(Tr("Move at your own pace"),Tr("Technique and reps are not judged. The “Replace” button swaps a movement for marching, and later you can exclude that movement for good. If the pain gets worse, press “It hurts, stop” or Esc."));
            Head(Tr("If it does not work"),Tr("Check in Windows that desktop apps may use the camera. Close other programs that use it. If you change the angle of the screen, set up the camera again. The app estimates your position from points on your body and is sometimes wrong. It does not identify anyone."));
            Note(Tr("Privacy and leaving a break"),Tr("The picture is visible only during the setup. In a break the model processes the frames locally. Esc closes a break at once without counting it. No system keys are blocked."));
            s.Children.Add(R(Act(Tr("Go to the camera"),()=>Go(Page.Camera)),Quiet(Tr("See an example"),PreviewBreak).Gap(l:9)).Gap(t:16));break;
          default:
            Head(Tr("About the plan and the exercises"),Tr("The plan is meant for the ordinary, familiar ache or stiffness of the lower back. Reps and limits are approximate. The app does not diagnose, does not replace a doctor and does not promise a healing effect. The camera is needed only for the breaks."));
            Head(Tr("How the warm-ups are chosen"),Tr("NICE and WHO recommend staying active and doing the exercise that suits you. No single type of exercise is proven to be best, so what matters is that you do it regularly and tolerate it well. There is no jerking, jumping, twisting or forced stretching here."));
            Head(Tr("Sources"),Sources+"\n\n"+Tr("None of these organisations has reviewed or endorsed this app."));
            Head(Tr("Model and components"),Tr("Google MoveNet SinglePose Lightning, ONNX by Xenova. Apache License 2.0. Original weights stored compressed without modifications. Microsoft WebView2 SDK, BSD-3-Clause. Microsoft Privacy Statement: https://aka.ms/privacy"));
            var field=new TextBox{Text="Vstan\n"+Project+"\n\n"+Assets.Read("LICENSE")+"\n\nMoveNet SinglePose Lightning\nhttps://huggingface.co/Xenova/movenet-singlepose-lightning\n\n"+Assets.Read("Apache-2.0.txt")+"\n\nMicrosoft WebView2\n\n"+Assets.Read("WebView2-LICENSE.txt"),IsReadOnly=true,Height=210,FontSize=12,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};s.Children.Add(field.Gap(t:12));break;
        }
        return Split(Card(choices,12).Top(),Card(s,22).Top(),227,0,15);
    }
    const string Project="https://github.com/Han-Soda/vstan";
    // Titles stay as they are published.
    const string Sources="NICE NG59 · Low back pain and sciatica, updated 2026\nWHO · Guideline for non-surgical management of chronic primary low back pain, 2023\nWalkBack trial · Walking and recurrence of low back pain, The Lancet, 2024\nWaongenngarm et al. · Active breaks in office workers, 2021\nNHS · Back pain\nNHS inform · Exercises to help with back pain\nWorcestershire Acute Hospitals NHS · Lower back pain\nMayo Clinic · Exercises to improve your core strength\nACE · McGill’s Big Three";
}
}
