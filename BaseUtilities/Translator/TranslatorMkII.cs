/*
 * Copyright 2025-2026 EDDiscovery development team
 *
 * Licensed under the Apache License, Version 2.0 (the "License"); you may not use this
 * file except in compliance with the License. You may obtain a copy of the License at
 *
 * http://www.apache.org/licenses/LICENSE-2.0
 * 
 * Unless required by applicable law or agreed to in writing, software distributed under
 * the License is distributed on an "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF
 * ANY KIND, either express or implied. See the License for the specific language
 * governing permissions and limitations under the License.
 */

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

public static class TranslatorExtensionsMkII
{
    static public string Tx(this string s)               // given english text translate. Works even if translator has not been initialised
    {
        return BaseUtils.TranslatorMkII.Instance.Translate(s);
    }
    static public string TxCond(this string s, bool translate)
    {
        return translate ? BaseUtils.TranslatorMkII.Instance.Translate(s) : s;
    }
    static public string TxIfDefined(this string s)
    {
        return BaseUtils.TranslatorMkII.Instance.IsDefined(s) ? BaseUtils.TranslatorMkII.Instance.Translate(s) : s;
    }
    static public string TxW(this string s, bool warn)      // if warn = true, normal Tx.  If not, only translate if there
    {
        return warn ? BaseUtils.TranslatorMkII.Instance.Translate(s) : BaseUtils.TranslatorMkII.Instance.IsDefined(s) ? BaseUtils.TranslatorMkII.Instance.Translate(s) : s;
    }
    static public string PTx(this string s)             // a marker to show its programatically translated later
    {
        return s;
    }
}

public interface ITranslatableControl
{
    bool TranslateDoChildren { get; }
}


namespace BaseUtils
{
    public class TranslatorMkII 
    {
        static public TranslatorMkII Instance
        {
            get
            {
                if (instance == null)
                    instance = new TranslatorMkII();
                return instance;
            }
        }

        // translations are loaded
        public bool Translating { get { return translations != null; } }

        // Debugging
        public bool OutputIDs { get; set; } = false;            // Output IDs to log
        public bool CompareTranslatedToCode { get; set; } = false;      // if set, will moan if the translate does not match the code

        // key list
        public IEnumerable<string> EnumerateIDs { get { return translations.Keys; } }
        
        public bool IsDefined(string id) => translations != null && translations.ContainsKey(id);

        // recorded in translator list if store source info is on during load
        static public bool IsSourceID(string id) { return id.StartsWith("SOURCE:"); }

        // true if translation is defined, returns translation text (may be null)
        public bool TryGetValue(string id, out string text)
        {
            text = null;
            if (translations.TryGetValue(id, out Entry value))
            {
                text = value.Foreign;
                return true;
            }
            return false;
        }

        // requires load to have originalenglish
        public bool TryGetEntry(string id, out Entry entry)
        {
            entry = null;
            if (translations.TryGetValue(id, out Entry value))
            {
                entry = value;
                return true;
            }
            return false;
        }

        public string Language { get; private set; }

        // these need the load options to have stores turned on
        public IEnumerable<string> EnumerateEnglish { get { return translations.Values.Select(x => x.English); } }
        public IEnumerable<string> Sections { get { return translations.Values.Where(x => x.English.HasChars()).Select(x => x.Section).Distinct(); } }
        public IEnumerable<string> Files { get { return translations.Values.Where(x => x.English.HasChars()).Select(x => x.File).Distinct(); } }
        public IEnumerable<string> FileNames { get { return translations.Values.Where(x => x.English.HasChars()).Select(x => Path.GetFileName(x.File)).Distinct(); } }

        // alter

        public void Delete(string id) { translations.Remove(id); }
        public void ReDefine(string id, string newdefine) { translations[id].Foreign = newdefine; }

        public string Insert(string id, bool after, string english, string foreign = null)
        {
            Dictionary<string, Entry> nt = new Dictionary<string, Entry>();
            string shatouse = english.CalcSha8();

            foreach (var kvp in translations)
            {
                if (kvp.Key == id)
                {
                    if (after)
                        nt.Add(kvp.Key, kvp.Value);

                    nt.Add(shatouse, new Entry(translations[kvp.Key]) { Foreign = foreign, English = english });
                    if (!after)
                        nt.Add(kvp.Key, kvp.Value);
                }
                else
                    nt.Add(kvp.Key, kvp.Value);
            }

            translations = nt;
            return shatouse;
        }

        public void ChangeSectionName(string id, string sectionname)
        {
            List<Tuple<string,Entry>> entries = new List<Tuple<string, Entry>>();

            foreach (var kvp in translations)
            {
                if (kvp.Key == id)
                {
                    bool insertit = true;
                    for( int i = entries.Count - 1; i >=0; i--)     // search back up and if we find a SECTION before anything else we can just replace
                    {
                        if (IsSourceID(entries[i].Item1))
                        {
                            if (entries[i].Item2.Foreign.StartsWithIIC("Section"))
                            {
                                entries[i].Item2.Foreign = "SECTION " + sectionname;
                                insertit = false;
                            }
                        }
                        else
                            break;
                    }

                    if ( insertit)
                        entries.Add(Tuple.Create("SOURCE:" + commentblankcount++.ToStringInvariant(), new Entry("-", "SECTION " + sectionname, translations[kvp.Key].File, translations[kvp.Key].Line, sectionname)));
                }

                entries.Add(Tuple.Create(kvp.Key, kvp.Value));
            }

            translations = entries.ToDictionary(k=>k.Item1, k=>k.Item2);
        }

        public string ChangeEnglish(string key, string newenglish)
        {
            Dictionary<string, Entry> nt = new Dictionary<string, Entry>();
            string shatouse = null;
            foreach (var kvp in translations)
            {
                if (kvp.Key == key)
                {
                    shatouse = newenglish.CalcSha8();
                    nt.Add(shatouse, new Entry(newenglish, translations[kvp.Key].Foreign, translations[kvp.Key].File, translations[kvp.Key].Line, translations[kvp.Key].Section));
                }
                else
                    nt.Add(kvp.Key, kvp.Value);
            }

            translations = nt;
            return shatouse;
        }

        public TranslatorMkII() // only use via debugging
        {
        }

        // You can call this multiple times if required for debugging purposes
        public bool LoadTranslation(string language,
                                    CultureInfo uicurrent,
                                    string[] txfolders,
                                    int includesearchupdepth,
                                    string logdir = null,       // if non null, logger is active
                                    string logfile = null,      // optionally set logfile
                                    bool storeenglish = false,
                                    bool storesourceinfo = false,
                                    string includefolderreject = "\\bin"       // use to reject include files in specific locations - for debugging
                                    )
        {
            if (logdir != null)
            {
                if (logger != null)
                    logger.Dispose();

                logger = new LogToFile();
                logger.SetFile(logdir, logfile ?? $"translator-ids-{language}.log", false);
            }

            translations = null;        // forget any

            List<Tuple<string, string>> languages = EnumerateLanguages(txfolders);

            //  uicurrent = CultureInfo.CreateSpecificCulture("it"); // debug

            Tuple<string, string> langsel = null;

            if (language == "Auto")
            {
                langsel = FindISOLanguage(languages, uicurrent.Name);

                if (langsel == null)
                    langsel = FindISOLanguage(languages, uicurrent.TwoLetterISOLanguageName);
            }
            else
            {
                langsel = languages.Find(x => Path.GetFileNameWithoutExtension(x.Item2).Equals(language, StringComparison.InvariantCultureIgnoreCase));
            }

            if (langsel == null)
                return false;

            Language = Path.GetFileNameWithoutExtension(langsel.Item2);

            System.Diagnostics.Trace.WriteLine("Translator Load Language " + langsel.Item1);
            logger?.WriteLine("Read " + langsel.Item2 + " from " + langsel.Item1);

            string tlfile = Path.Combine(langsel.Item1, langsel.Item2);

            // tlx faster load

            if (Path.GetExtension(tlfile).Equals(".tlx", StringComparison.InvariantCultureIgnoreCase))
            {
                return ReadFromFile(tlfile);
            }
            else
                return LoadFile(tlfile,includesearchupdepth,includefolderreject,storeenglish,storesourceinfo);
        }

        /// <summary>
        /// Load a tx file
        /// </summary>
        /// <param name="tlfile"></param>
        /// <param name="storeenglish"></param>
        /// <param name="storesourceinfo"></param>
        /// <param name="includesearchupdepth"> 0 = this folder only, -1 disable ignore include, else 2 = search up 2 folders etc</param>
        /// <param name="includefolderreject">ignore include folders with this pattern</param>
        /// <returns></returns>

        public bool LoadFile(string tlfile, int includesearchupdepth = 0, string includefolderreject = "\\bin", bool storeenglish = true, bool storesourceinfo = true)
        {
            using (LineReader lr = new LineReader())
            {
                if (lr.Open(tlfile))
                {
                    translations = new Dictionary<string, Entry>();

                    commentblankcount = 1;
                    string section = "Not Set";

                    string line = null;
                    while ((line = lr.ReadLine()) != null)
                    {
                        line = line.Trim();
                        bool sectionline = line.StartsWith("SECTION ", StringComparison.InvariantCultureIgnoreCase);
                        if (line.Length == 0 || line.StartsWith("//") || sectionline)
                        {
                            if (storesourceinfo)
                            {
                                if (sectionline)
                                    section = line.Substring(8).Trim();
                                string id = "SOURCE:" + commentblankcount++;      // record the information
                                translations[id] = new Entry("-",line, lr.CurrentFile, lr.CurrentLine, section);
                            }
                        }
                        else if (line.StartsWith("Include", StringComparison.InvariantCultureIgnoreCase))
                        {
                            if (storesourceinfo)                            // we store these as comments so they can be spitted back out by translatenormalise
                            {
                                string id = "SOURCE:" + commentblankcount++;
                                translations[id] = new Entry("-",line, lr.CurrentFile, lr.CurrentLine, "" );
                            }

                            if (includesearchupdepth >= 0)       // if enabled
                            {
                                line = line.Mid(7).Trim();

                                DirectoryInfo di = new DirectoryInfo(Path.GetDirectoryName(tlfile));

                                string filename = null;

                                string fileinroot = Path.Combine(di.FullName, line);

                                if (File.Exists(fileinroot))   // first we prefer files in the same folder..
                                {
                                    filename = fileinroot;
                                }
                                else
                                {
                                    di = di.GetDirectoryAbove(includesearchupdepth);        // then search the tree, first jump up search depth amount

                                    try
                                    {
                                        FileInfo[] allFiles = Directory.EnumerateFiles(di.FullName, line, SearchOption.AllDirectories).Select(f => new FileInfo(f)).OrderBy(p => p.LastWriteTime).ToArray();

                                        if (allFiles.Length > 0)
                                        {
                                            var selected = allFiles.Where((x) => !x.DirectoryName.Contains(includefolderreject));       // reject folders with this pattern..files
                                            if (selected.Count() > 0)
                                                filename = selected.First().FullName;
                                        }
                                    }
                                    catch { }
                                }

                                if (filename == null || !lr.Open(filename))     // if no file found, or can't open..
                                {
                                    System.Diagnostics.Debug.WriteLine("*** Cannot include " + line);
                                    logger?.WriteLine(string.Format("*** Cannot include {0}", line));
                                }
                                else
                                {
                                    System.Diagnostics.Trace.WriteLine("Translator Reading language file " + filename);
                                    logger?.WriteLine("Readingfile " + filename);
                                }
                            }
                        }
                        else
                        {
                            StringParser s = new StringParser(line);
                            string id = s.NextWord(" :");

                            if (s.IsCharMoveOn(':'))
                            {
                                string orgenglish = s.NextQuotedWord(replaceescape: true);  // first is the original english version

                                string foreign = null;
                                bool err = false;

                                if (s.IsStringMoveOn("=>"))
                                {
                                    foreign = s.NextQuotedWord(replaceescape: true);
                                    err = foreign == null;
                                    if (err)
                                    {
                                        logger?.WriteLine(string.Format("*** Translator ID but no translation text {0}", id));
                                        System.Diagnostics.Debug.WriteLine("*** Translator ID but no translation text {0}", id);
                                    }
                                }
                                else if (s.IsCharMoveOn('@'))
                                {
                                    foreign = null;
                                }
                                else
                                {
                                    logger?.WriteLine(string.Format("*** Translator ID bad format {0}", id));
                                    System.Diagnostics.Debug.WriteLine("*** Translator ID bad format {0}", id);
                                    err = true;
                                }

                                if (err != true)
                                {
                                    if (!translations.ContainsKey(id))
                                    {
                                        // System.Diagnostics.Debug.WriteLine($"{lr.CurrentFile} {lr.CurrentLine} {id} => `{orgenglish}` => {foreign} ");

                                        if (logger != null)
                                            logger?.WriteLine(string.Format("New {0}: \"{1}\" => \"{2}\"", id, orgenglish, foreign));

                                        translations[id] = new Entry(foreign);

                                        if (storeenglish)
                                        {
                                            //if ( orgenglish.Contains("Tab setup failure")) { }

                                            translations[id].English = orgenglish;
                                            if ( orgenglish.CalcSha8() != id)
                                            {
                                                System.Diagnostics.Trace.WriteLine("ID is wrong vs Orginal english");
                                                id = orgenglish.CalcSha8();
                                            }
                                        }

                                        if (storesourceinfo)
                                        {
                                            translations[id].File = lr.CurrentFile;
                                            translations[id].Line = lr.CurrentLine;
                                            translations[id].Section = section;
                                        }
                                    }
                                    else
                                    {
                                        string errt = $"Translator Repeat {lr.CurrentFile}:{lr.CurrentLine} '{id}";
                                        logger?.WriteLine(errt);
                                        System.Diagnostics.Debug.WriteLine(errt);
                                    }
                                }
                            }
                            else
                            {
                                string errt = $"Line misformat {lr.CurrentFile}:{lr.CurrentLine} '{line}";
                                logger?.WriteLine(errt);
                                System.Diagnostics.Debug.WriteLine(errt);
                            }
                        }
                    }

                    return true;
                }
                else
                    return false;
            }
        }

        // write keys to a file - much faster to load than normal version
        public bool WriteToFile(string filename)
        {
            StringBuilder sp = new StringBuilder(200000);
            foreach (var v in translations)
            {
                sp.Append(v.Key);
                sp.Append(":");
                if (v.Value != null)
                    sp.Append(v.Value);
                else
                { }
                sp.Append('\0');
            }

            return FileHelpers.TryWriteToFile(filename, sp.ToString());
        }

        // faster load
        public bool ReadFromFile(string filename)
        {
            translations = new Dictionary<string, Entry>();
            string st = FileHelpers.TryReadAllTextFromFile(filename);
            if (st != null)
            {
                StringParser sp = new StringParser(st);
                while (!sp.IsEOL)
                {
                    string key = sp.NextWord(':');
                    sp.MoveOn(1);
                    string value = sp.NextWord('\0');
                    sp.MoveOn(1);
                    if (value.Length > 0)
                        translations[key] = new Entry(value);
                    else
                        translations[key] = null;
                }
                return true;
            }
            return false;
        }

        static public List<Tuple<string, string>> EnumerateLanguages(string[] txfolders)        // return folder, language file, without repeats
        {
            List<Tuple<string, string>> languages = new List<Tuple<string, string>>();

            //System.Diagnostics.Trace.WriteLine($"Working folder {Directory.GetCurrentDirectory()}");

            foreach (string folder in txfolders)
            {
                try
                {
                    //System.Diagnostics.Trace.WriteLine($"Try folder {folder}");
                    if (Directory.Exists(folder))       // stops any unness asserts
                    {
                       
                        List<FileInfo> allFiles = Directory.EnumerateFiles(folder, "*.tlf", SearchOption.TopDirectoryOnly).Select(f => new FileInfo(f)).OrderBy(p => p.LastWriteTime).ToList();
                        allFiles.AddRange(Directory.EnumerateFiles(folder, "*.tlx", SearchOption.TopDirectoryOnly).Select(f => new FileInfo(f)).OrderBy(p => p.LastWriteTime).ToList());
                        
                        foreach (FileInfo f in allFiles)
                        {
                            if (languages.Find(x => x.Item2.Equals(f.Name)) == null)        // if not already found this language, add
                            {
                                languages.Add(new Tuple<string, string>(folder, f.Name));   // folder and name
                             //   System.Diagnostics.Trace.WriteLine($"Found translation file {f.FullName}");
                            }
                        }
                    }
                }
                catch { }
            }

            return languages;
        }

        static public List<string> EnumerateLanguageNames(string[] txfolders)
        {
            List<Tuple<string, string>> languages = BaseUtils.TranslatorMkII.EnumerateLanguages(txfolders);
            return (from x in languages select Path.GetFileNameWithoutExtension(x.Item2)).ToList();
        }

        static public Tuple<string, string> FindISOLanguage(List<Tuple<string, string>> lang, string isoname)    // take filename part only, see if filename text-<iso> is present
        {
            return lang.Find(x =>
            {
                string filename = Path.GetFileNameWithoutExtension(x.Item2);
                int dash = filename.IndexOf('-');
                return dash != -1 && filename.Substring(dash + 1).Equals(isoname);
            });
        }

        static public string SHAKey(string english)
        {
            return english.CalcSha8();
        }

        // Translate string. Normal is the english text, ID is the ID to look up.
        // if translator is off english is returned.
        // any <code> items are returned as is.

        public string Translate(string english, bool warn = true)
        {
            if (translations != null && !english.StartsWith("<code"))
            {
                string key = english.CalcSha8();
                if (OutputIDs)
                {
                    string tx = "ID lookup " + key + " Value " + (translations.ContainsKey(key) ? (translations[key]?.Foreign ?? "Null") : "Missing");
                    logger?.WriteLine(tx);
                }

                if (!translations.ContainsKey(key))     // if we don't have the key, try the full version, in case we ever have a clash
                {
                    key = english.CalcSha();
                }

                if ( translations.TryGetValue(key, out Entry entry))
                { 
                    if (CompareTranslatedToCode && entry?.English != null && entry.English != english)
                    {
                        logger?.WriteLine($"Difference Key {key} code `{english}` translation file had `{entry.English}`");
                    }

#if DEBUG
                    return entry?.Foreign ?? english.QuoteFirstAlphaDigit();     // debug more we quote them to show its not translated, else in release we just print
#else
                    return entry?.Foreign ?? english;
#endif
                }
                else
                {
                    if (warn)
                    {
                        logger?.WriteLine($"{key}: {english.EscapeControlChars().AlwaysQuoteString()} @");
                        Debugger.TraceBreak($"*** MKII Missing Translate ID:\r\n{english.CalcSha8()}: {english.EscapeControlChars().AlwaysQuoteString()} @");
                    }
                    string errtext = "! " + english + " !";          // no id at all, use ! to indicate
                    translations[key] = new Entry(errtext);
                    return errtext;
                }
            }
            else
                return english;
        }

        // translate controls, verify control name is in enumset.
        // controls can be marked <code to say don't translate

        //[System.Diagnostics.DebuggerHidden]
        public void TranslateControls(Control ctrl, int minlen = 2, bool traceit = false)
        {
            bool translatable = ctrl is ITranslatableControl || ctrl is Label || ctrl is TabPage;

            if (translatable)      // these are translatable
            {
                // ignore if there is nothing to translate or starts with <code

                if (ctrl.Text?.Length >= minlen && ctrl.Text.HasLetterChars() && !ctrl.Text.StartsWith("<code"))
                {
                    string txtext = Translate(ctrl.Text);
                    if (traceit) System.Diagnostics.Debug.WriteLine($"TX `{ctrl.Text}` -> `{txtext}`");

                    ctrl.Text = txtext;
                }
            }


            // if datagrid view, we need to deal with headers
            if (ctrl is DataGridView)
            {
                DataGridView v = ctrl as DataGridView;
                foreach (DataGridViewColumn col in v.Columns)
                {
                    if (col.HeaderText != null && col.HeaderText.Length >= minlen && col.HeaderText.HasLetterChars())
                    {
                        string txtext = Translate(col.HeaderText);

                        col.HeaderText = txtext;
                    }
                }
            }

            // splitterpanel is a panel
            bool dochildren = ctrl is ITranslatableControl tc ? tc.TranslateDoChildren : (ctrl is Form || ctrl is UserControl || ctrl is Panel || ctrl is SplitContainer);

            if (traceit) System.Diagnostics.Debug.WriteLine($"Tx {ctrl.Name} {ctrl.GetType().Name}  translateable {translatable} dochildren {dochildren}");

            if (dochildren)
            {
                // do sub controls
                foreach (Control c in ctrl.Controls)
                {
                    TranslateControls(c, minlen, traceit);
                }
            }
        }

        //[System.Diagnostics.DebuggerHidden]
        public void TranslateTooltip(ToolTip tt, Control ctrl)
        {
            string defaulttooltiptext = tt.GetToolTip(ctrl);

            if (defaulttooltiptext != null && defaulttooltiptext.Length > 1 && defaulttooltiptext.HasLetterChars() && !defaulttooltiptext.StartsWith("<code"))
            {
                string txtext = Translate(defaulttooltiptext);
                tt.SetToolTip(ctrl, txtext);
            }

            foreach (Control c in ctrl.Controls)
            {
                TranslateTooltip(tt, c);
            }
        }

        //[System.Diagnostics.DebuggerHidden]
        public void TranslateToolstrip(ToolStrip ctrl)
        {
            foreach (ToolStripItem msi in ctrl.Items)
            {
                TranslateToolstrip(msi);
            }
        }

        private void TranslateToolstrip(ToolStripItem msi)
        {
            string itemname = msi.Name;

            if (msi.Text != null && msi.Text.Length > 1 && msi.Text.HasLetterChars() && !msi.Text.StartsWith("<code"))
            {
                string txtext = Translate(msi.Text);
                msi.Text = txtext;
            }

            var ddi = msi as ToolStripDropDownItem;

            if (ddi != null)
            {
                foreach (ToolStripItem dd in ddi.DropDownItems)
                {
                    TranslateToolstrip(dd);
                }
            }
        }

        private LogToFile logger = null;

        [System.Diagnostics.DebuggerDisplay("{System.IO.Path.GetFileNameWithoutExtension(File)}:{Line} {Section} : '{English}' = '{Foreign}`")]
        public class Entry
        {
            public string English { get; set; }
            public string Foreign { get; set; }
            public string Section { get; set; }
            public string File { get; set; }
            public int Line { get; set; }

            public Entry(Entry other)
            {
                English = other.English;
                Foreign = other.Foreign;
                Section = other.Section;
                File = other.File;
                Line = other.Line;

            }
            public Entry(string english, string foreign, string file, int line, string section)
            {
                English = english;
                Foreign = foreign;
                Section = section;
                File = file;
                Line = line;
            }
            public Entry(string foreign)
            {
                Foreign = foreign;
            }
        }

        private Dictionary<string, Entry> translations = null;         // translation id -> translation. Translation result can be null, which means, use the in-game english string
        private static TranslatorMkII instance;
        private int commentblankcount;

    }
}
