using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
namespace Vstan {
// The text in the code is English and is the key at the same time. Every other language is one file in assets\lang
// with pairs "English text": "translation". To add a language, copy ru.json, translate the right side and build again.
// The part of a key after "|" only tells equal English words apart. It is never shown.
internal static class Lang {
    static readonly Dictionary<string,Dictionary<string,string>> files=Load();
    static Dictionary<string,string> words;
    internal static string Code{get;private set;}="en";
    internal static CultureInfo Culture{get;private set;}=CultureInfo.GetCultureInfo("en-US");
    // Codes and names for the settings.
    internal static readonly List<KeyValuePair<string,string>> All=
        new[]{new KeyValuePair<string,string>("en","English")}.Concat(files.OrderBy(f=>f.Key).Select(f=>new KeyValuePair<string,string>(f.Key,f.Value["_name"]))).ToList();

    static Dictionary<string,Dictionary<string,string>> Load(){
        var found=new Dictionary<string,Dictionary<string,string>>();var me=typeof(Lang).Assembly;
        foreach(var n in me.GetManifestResourceNames().Where(n=>n.StartsWith("lang.") && n.EndsWith(".json")))
            using(var r=new StreamReader(me.GetManifestResourceStream(n)))found[n.Substring(5,n.Length-10)]=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(r.ReadToEnd());
        return found;
    }
    // The app starts in English. Any other language is chosen in the settings.
    internal static void Use(string code){
        if(!files.TryGetValue(code,out words))code="en";
        Code=code;
        // Dates follow the region of the user when it speaks the same language, for example British English.
        var here=CultureInfo.CurrentCulture;
        Culture=here.TwoLetterISOLanguageName==code && !here.IsNeutralCulture?here:CultureInfo.GetCultureInfo(code=="en"?"en-US":CultureInfo.CreateSpecificCulture(code).Name);
    }
    internal static string Tr(string text,params object[] args){
        if(string.IsNullOrEmpty(text))return text;
        string s=null;
        if(words==null || !words.TryGetValue(text,out s) || string.IsNullOrWhiteSpace(s)){
#if QA
            if(words!=null)Missing.Add(text);
#endif
            int mark=text.LastIndexOf('|');s=mark<0?text:text.Substring(0,mark);
        }
        return args.Length==0?s:string.Format(Culture,s,args);
    }
    // Marks a text that is translated later, when it is shown.
    internal static string Mark(string text)=>text;
#if QA
    internal static readonly HashSet<string> Missing=new HashSet<string>();
#endif
}
}
