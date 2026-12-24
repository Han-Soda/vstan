using System;
using System.Collections.Generic;
using System.Linq;
using static Vstan.Lang;
namespace Vstan {
internal enum Motion { Ready, March, Heels, Shoulders, Sway, Stride, SideStep, Rock, Chest, Reach, HipSide, HipBack, Balance, HipOpen, Pelvic, Hinge, Breath, Dog, Side, Seat, Cat, Bridge, Curl }
// Muscle groups are used to spread the load between breaks, not for medical advice.
internal enum Zone { Walk, Calves, Hips, Front, Upper, Spine, Balance, Core, Legs, Calm }
// What the camera may see during a movement without stopping the clock.
[Flags] internal enum Allow { None=0, Knee=1, Dip=2, Rise=4, Steady=8 }
internal sealed class Exercise {
    internal readonly string Id;
    internal readonly Zone Zone;
    internal readonly int Load;            // 0 any day, 1 light work, 2 strength or a deeper range
    internal readonly Motion Motion;
    // Texts are kept in English and translated when they are used.
    readonly string name,brief;string tip="",cue="",half="",easier="",why="";
    internal string Name=>Tr(name);internal string Short=>Tr(brief);
    internal string Tip{get=>Tr(tip);set=>tip=value;}
    internal string Cue{get=>Tr(cue);set=>cue=value;}
    internal string Half{get=>Tr(half);set=>half=value;}
    internal string Easier{get=>Tr(easier);set=>easier=value;}
    internal string Why{get=>Tr(why);set=>why=value;}
    internal double Seconds=20,Period=4;
    internal bool Sides,Floor,Chair,Plan,Extra;
    internal Allow Allow;
    internal bool Timer=>Floor||Chair;     // the camera cannot confirm these positions
    internal string Where=>Chair?Tr("With a chair"):Floor?Tr("On the floor"):Tr("Standing");
    internal Exercise(string id,string title,string tab,Zone zone,int load,Motion motion){
        Id=id;name=title;brief=tab;Zone=zone;Load=load;Motion=motion;
    }
}
internal static class Library {
    internal static readonly Exercise[] All={
        new Exercise("march",Mark("March in place"),Mark("March"),Zone.Walk,0,Motion.March){Seconds=25,Period=5d/3,Allow=Allow.Knee,
            Tip=Mark("March at a comfortable pace. Lift your feet a little and let your arms swing."),
            Cue=Mark("March in place. Take small steps."),
            Easier=Mark("Step from foot to foot without lifting your toes off the floor."),
            Why=Mark("Ordinary walking is the most accessible activity for your back. In the WalkBack trial, a walking programme delayed new episodes of low back pain.")},
        new Exercise("stride",Mark("Brisk march"),Mark("Brisk"),Zone.Walk,0,Motion.Stride){Seconds=25,Period=1.5,Allow=Allow.Knee,
            Tip=Mark("March a little faster. Bend your elbows and swing your arms freely from the shoulders."),
            Cue=Mark("March a little faster. Let your arms swing freely."),
            Easier=Mark("Go back to an ordinary march and let your arms hang."),
            Why=Mark("The same walking, only livelier. A free arm swing also relaxes the shoulders after typing.")},
        new Exercise("sidestep",Mark("Side steps"),Mark("Sideways"),Zone.Walk,0,Motion.SideStep){Seconds=24,Period=4,Allow=Allow.Knee|Allow.Rise,
            Tip=Mark("Step to the side, bring the other foot in, then go back. Soft knees, upright body."),
            Cue=Mark("Side steps. Step out, bring the foot in, and back."),
            Easier=Mark("Take a shorter step, or just shift your weight from foot to foot."),
            Why=Mark("Wakes up the muscles at the sides of the hips, which hardly work while you sit.")},
        new Exercise("heels",Mark("Heel raises"),Mark("Heels"),Zone.Calves,1,Motion.Heels){Seconds=20,Period=10d/3,Allow=Allow.Rise,
            Tip=Mark("Smoothly lift both heels and lower them. You can hold on to something stable for balance."),
            Cue=Mark("Smoothly lift and lower both heels. You can hold on to something stable."),
            Easier=Mark("Lift your heels just an inch."),
            Why=Mark("Working calves help the blood move in your legs after a long sit.")},
        new Exercise("rock",Mark("Heel-to-toe rocks"),Mark("Rocks"),Zone.Calves,0,Motion.Rock){Seconds=20,Period=4,Allow=Allow.Rise,
            Tip=Mark("Rock smoothly from your heels to your toes and back. Keep your knees slightly bent."),
            Cue=Mark("Heel-to-toe rocks. From heels to toes and back, smoothly."),
            Easier=Mark("Lift only your toes and leave your heels on the floor."),
            Why=Mark("Gently loosens the ankles and calves. Easier than heel raises.")},
        new Exercise("sway",Mark("Weight shifts"),Mark("Shifts"),Zone.Calm,0,Motion.Sway){Seconds=20,Period=4,Allow=Allow.Rise,
            Tip=Mark("Gently shift your weight from foot to foot. Keep both feet on the floor and your hips level."),
            Cue=Mark("Gently shift your weight from foot to foot. Keep both feet on the floor."),
            Easier=Mark("Make the movement smaller."),
            Why=Mark("Gently puts your weight back on both legs. It also suits an easy day.")},
        new Exercise("shoulders",Mark("Shoulder rolls"),Mark("Shoulders"),Zone.Upper,0,Motion.Shoulders){Seconds=20,Period=4,Allow=Allow.Rise,
            Tip=Mark("Roll both shoulders up, back and down. Make small circles and keep your arms relaxed."),
            Cue=Mark("Slowly roll your shoulders back. Keep your arms relaxed."),
            Easier=Mark("Simply lift and lower your shoulders."),
            Why=Mark("Eases tension in the shoulders and upper back after desk work.")},
        new Exercise("chest",Mark("Chest opener"),Mark("Chest"),Zone.Upper,0,Motion.Chest){Seconds=25,Period=5,Allow=Allow.Rise,
            Tip=Mark("Bend your elbows. Gently draw your shoulder blades together, then let go. Don’t arch your lower back."),
            Cue=Mark("Bend your elbows. Gently draw your shoulder blades together and let go."),
            Easier=Mark("Draw the shoulder blades together just a little and keep your elbows lower."),
            Why=Mark("The opposite of a keyboard posture: the shoulders go back and the chest opens.")},
        new Exercise("reach",Mark("Overhead reach"),Mark("Reach"),Zone.Upper,0,Motion.Reach){Seconds=24,Period=6,Allow=Allow.Rise,
            Tip=Mark("Breathe in, raise your arms and grow tall through the top of your head. Breathe out and lower them. Don’t lean back."),
            Cue=Mark("Breathe in, arms up. Breathe out, arms down."),
            Easier=Mark("Raise your arms only to shoulder height."),
            Why=Mark("Gently straightens the back after sitting, without arching the lower back.")},
        new Exercise("hipside",Mark("Leg to the side"),Mark("Side leg"),Zone.Hips,1,Motion.HipSide){Seconds=30,Period=3,Sides=true,Allow=Allow.Knee,
            Tip=Mark("Hands on your waist. Smoothly move a straight leg out to the side and bring it back. Don’t tilt your body."),
            Cue=Mark("Hands on your waist. Smoothly move your left leg out to the side."),Half=Mark("Now the right leg."),
            Easier=Mark("Move the leg just a hand’s width and hold on to something stable."),
            Why=Mark("Works the muscles at the sides of the hips. They keep the pelvis level when you stand and walk.")},
        new Exercise("hipback",Mark("Leg back"),Mark("Leg back|tab"),Zone.Hips,1,Motion.HipBack){Seconds=30,Period=3,Sides=true,Allow=Allow.Knee,
            Tip=Mark("Hands on your waist. Smoothly move a straight leg back and return. Don’t arch your lower back."),
            Cue=Mark("Hands on your waist. Smoothly move your left leg back."),Half=Mark("Now the right leg."),
            Easier=Mark("Just slide your toes back without lifting them off the floor."),
            Why=Mark("Works the glutes, which have been resting on the chair. Your lower back stays still.")},
        new Exercise("balance",Mark("Single-leg balance"),Mark("Balance"),Zone.Balance,1,Motion.Balance){Seconds=30,Period=6,Sides=true,Allow=Allow.Knee,
            Tip=Mark("Shift your weight to one leg and lift the other a little. You can hold on to something stable."),
            Cue=Mark("Lift your left foot a little and keep your balance."),Half=Mark("Switch legs."),
            Easier=Mark("Keep the toes of the other foot on the floor."),
            Why=Mark("The hip and core muscles learn to hold the body without bending or extra weight.")},
        new Exercise("hipopen",Mark("Gentle step back"),Mark("Step back"),Zone.Front,1,Motion.HipOpen){Seconds=30,Period=5,Sides=true,Allow=Allow.Dip|Allow.Knee,
            Tip=Mark("Step one foot back, heel up. Gently move your hips forward and back. No jerking, no pain."),
            Cue=Mark("Step your left foot back. Gently move your hips forward and back."),Half=Mark("Now the right foot back."),
            Easier=Mark("Take a shorter step and hold on to something stable."),
            Why=Mark("The front of the hip stays bent for hours on a chair. Here it straightens smoothly, without a forced stretch.")},
        new Exercise("pelvic",Mark("Pelvic tilts"),Mark("Pelvis"),Zone.Spine,0,Motion.Pelvic){Seconds=20,Period=4,Allow=Allow.Rise,
            Tip=Mark("Soft knees. Tuck your pelvis under a little and let go. It is a small movement."),
            Cue=Mark("Soft knees. Tuck your pelvis under a little and let go."),
            Easier=Mark("Make the movement barely visible."),
            Why=Mark("A small movement gives the lower back its mobility back. You choose the range.")},
        new Exercise("hinge",Mark("Hip hinge"),Mark("Hinge"),Zone.Spine,2,Motion.Hinge){Seconds=18,Period=6,Allow=Allow.Dip,
            Tip=Mark("Move your hips back and slide your palms down your thighs. Keep your back straight and the bend shallow."),
            Cue=Mark("Move your hips back and bend forward a little. Your palms slide down your thighs. Then return."),
            Easier=Mark("Bend only a hand’s width or two, no deeper."),
            Why=Mark("Brings back the habit of bending at the hips instead of the lower back. Appears after two weeks of the plan and several comfortable sessions.")},
        new Exercise("breath",Mark("Calm breathing"),Mark("Breathing"),Zone.Calm,0,Motion.Breath){Seconds=27,Period=9,Allow=Allow.Rise,
            Tip=Mark("Stand tall with your shoulders down. Breathe in through your nose, and make the out-breath a little longer."),
            Cue=Mark("Breathe calmly. Make the out-breath a little longer than the in-breath."),
            Easier=Mark("Breathe at your usual pace."),
            Why=Mark("A long out-breath helps let go of extra tension. It suits any day.")},

        new Exercise("dog",Mark("Bird dog"),Mark("Bird dog|tab"),Zone.Core,2,Motion.Dog){Floor=true,Plan=true,Sides=true,
            Tip=Mark("Reach long. Don’t arch your lower back and don’t turn your hips. Breathe evenly."),
            Easier=Mark("Keep both hands on the floor and move only the leg."),
            Why=Mark("Part of your plan and of McGill’s Big Three. The core keeps the back still while an arm and a leg move.")},
        new Exercise("side",Mark("Side plank from the knees"),Mark("Side plank"),Zone.Core,2,Motion.Side){Floor=true,Plan=true,Sides=true,
            Tip=Mark("Lift your hips. Shoulder, hip and knee in line. If you feel a sharp pain, come down at once."),
            Easier=Mark("Hold for 2–3 seconds. If you feel a sharp pain, skip it."),
            Why=Mark("Part of your plan and of McGill’s Big Three. Strengthens the sides of the body without bending.")},
        new Exercise("seat",Mark("Sit to stand"),Mark("Sit to stand|tab"),Zone.Legs,2,Motion.Seat){Chair=true,Plan=true,
            Tip=Mark("Lean slightly forward from the hips, stand up and slowly sit down. Use your hands if needed."),
            Easier=Mark("Use a higher chair or push off with your hands."),
            Why=Mark("Part of your plan. Trains the legs and glutes with an everyday movement.")},
        new Exercise("cat",Mark("Cat–camel"),Mark("Cat–camel|tab"),Zone.Spine,1,Motion.Cat){Floor=true,
            Tip=Mark("Smoothly round your back, then let it sink gently. Only as far as feels comfortable."),
            Easier=Mark("Move only half as far."),
            Why=Mark("Calmly moves the spine without the weight of the body on it. It is not a stretch: smoothness matters, not depth.")},
        new Exercise("bridge",Mark("Glute bridge"),Mark("Bridge"),Zone.Legs,2,Motion.Bridge){Floor=true,Extra=true,
            Tip=Mark("Squeeze your glutes and lift your hips until your body is in a straight line. Don’t arch your lower back."),
            Easier=Mark("Lift your hips only a little."),
            Why=Mark("Works the glutes and the back of the thighs while your back rests on the floor. An alternative to the sit-to-stand.")},
        new Exercise("curl",Mark("McGill curl-up"),Mark("Curl-up"),Zone.Core,2,Motion.Curl){Floor=true,Extra=true,
            Tip=Mark("Palms under your lower back. Lift your head and shoulders a little and keep your lower back still."),
            Easier=Mark("Just tighten your abdomen and keep your head down."),
            Why=Mark("The third exercise of McGill’s Big Three. It is not a crunch: only the head and shoulders move. An alternative to the bird dog.")}
    };
    static readonly Dictionary<string,Exercise> map=All.ToDictionary(e=>e.Id);
    internal static Exercise Get(string id)=>map[id];
    internal static bool Has(string id)=>id!=null && map.ContainsKey(id);
    // Two slots of the plan have an optional equivalent. The volume never grows because of it.
    internal static string Twin(string id)=>id=="dog"?"curl":id=="seat"?"bridge":null;
}
}
