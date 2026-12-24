using System;
using System.Collections.Generic;
using System.Globalization;
using System.Media;
using static Vstan.Lang;
namespace Vstan {
internal sealed partial class Shell {
    dynamic voice;
    string voiceFor;                       // the language this voice was chosen for
    // A Windows voice that speaks the language of the program. The one chosen in the Windows settings comes first.
    static dynamic Speaker(){
        var kind=Type.GetTypeFromProgID("SAPI.SpVoice");if(kind==null)return null;
        dynamic speaker=Activator.CreateInstance(kind),best=null;int points=0,language=CultureInfo.GetCultureInfo(Code).LCID&0x3FF;
        void look(dynamic token,int extra){
            string speaks;try{speaks=(string)token.GetAttribute("Language");}catch{return;}     // some voices do not name it
            foreach(var part in speaks.Split(';')){
                if(!int.TryParse(part,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out int id) || (id&0x3FF)!=language)continue;
                int n=1+extra+(id==Culture.LCID?1:0);if(n>points){points=n;best=token;}
            }
        }
        try{look(speaker.Voice,2);}catch{}
        dynamic all=speaker.GetVoices("","");for(int i=0;i<all.Count;i++)look(all.Item(i),0);
        if(best==null)return null;
        speaker.Voice=best;speaker.Rate=1;return speaker;
    }
    double voiceAt;
    bool CanSpeak{get{
        // A voice can be added, and the sound device can come back, while the program runs.
        if(voiceFor!=Code || voice==null && Now-voiceAt>20){voiceFor=Code;voiceAt=Now;voice=null;try{voice=Speaker();}catch{}}
        return voice!=null;
    }}
    // Local Windows speech. A new phrase replaces the previous one, counting waits for its turn.
    void Say(string text,bool count=false){
#if QA
        if(text!="")said.Add(text);
        if(!AllowSpeech && !slowVoice)return;
#endif
        if(!state.Sound && text!="")return;
        // The voice reports about 0.7 s of silence after every phrase as speech. A number may follow a short command at once.
        if(count && Talking && !brief)return;
        if(text!="")brief=text.Length<15;
#if QA
        if(slowVoice){Pretend(text);return;}
#endif
        try{
            if(text!=""?CanSpeak:voice!=null){voice.Speak(text,3);spokeAt=text==""?-9:Now;if(text!="")feed?.Quiet(true);}
            else if(text.Length>0 && !count)SystemSounds.Asterisk.Play();
        }catch {voice=null; if(text.Length>0 && !count)SystemSounds.Asterisk.Play();}
    }
    // The voice starts 0.1 to 0.2 s after a call and reports nothing until then.
    bool brief;double spokeAt=-9;
#if QA
    // Checks know the length of every phrase and hear what is cut off.
    bool slowVoice;double talkEnd;string last1="";
    readonly List<string> cut=new List<string>(),heard=new List<string>();
    void Pretend(string text){
        if(text==""){talkEnd=0;return;}
        if(Now<talkEnd-.7-.03)cut.Add(last1+" / "+text);
        last1=text;heard.Add(text);talkEnd=Now+Math.Max(0,Length(text))+.7;
    }
    bool Talking=>slowVoice && Now<talkEnd;
#else
    bool Talking{get{try{return voice!=null && (Now-spokeAt<.4 || (int)voice.Status.RunningState==2);}catch{return false;}}}
#endif
}
}
