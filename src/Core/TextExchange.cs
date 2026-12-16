using System.Text;
using System.Text.Json;

namespace GodotLocalization;

public sealed record CsvTable(List<List<string>> Rows,string Encoding,string Delimiter);
public sealed record TextDocument(List<Term> Terms,string Encoding,string Delimiter);

public static class TextExchange
{
    static readonly string[] Columns=["key","original","translation","context","confidence","sources","obsolete"];
    public static List<Term> Read(string path,bool collapse=true,string encoding="auto",string delimiter="auto")=>ReadDocument(path,collapse,encoding,delimiter).Terms;
    public static TextDocument ReadDocument(string path,bool collapse=true,string encoding="auto",string delimiter="auto")
    {
        if(!Path.GetExtension(path).Equals(".csv",StringComparison.OrdinalIgnoreCase))return new(TextExtractor.ReadTerms(path,collapse),"JSON","");
        var table=ReadCsv(path,encoding,delimiter);var rows=table.Rows;
        if(rows.Count==0)throw new InvalidDataException("CSV 词表为空。");
        var aliases=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"source","original"},{"原文","original"},{"译文","translation"},{"翻译","translation"},{"翻译列","translation"},{"translated","translation"},{"target","translation"},{"键","key"},{"上下文","context"},{"来源","context"},{"类型","confidence"},{"过期","obsolete"}};
        var header=rows[0].Select(s=>s.Trim()).Select(s=>aliases.GetValueOrDefault(s,s.ToLowerInvariant())).ToArray();
        if(header.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=header.Length)throw new InvalidDataException("CSV 表头包含重复列。");
        if(!header.Contains("original")||!header.Contains("translation"))throw new InvalidDataException("CSV 需要 original 和 translation 两列（或原文、译文）。");
        var terms=new List<Term>();
        for(int n=1;n<rows.Count;n++)
        {
            var row=rows[n];if(row.Count==1&&row[0].Length==0)continue;
            if(row.Count!=header.Length)throw new InvalidDataException($"CSV 第 {n+1} 条记录的列数与表头不一致。");
            string Get(string name){int i=Array.IndexOf(header,name);return i<0?"":row[i];}
            string original=Get("original");if(original.Length==0){if(row.All(s=>s.Length==0))continue;throw new InvalidDataException($"CSV 第 {n+1} 条记录缺少原文。");}
            var t=new Term{Original=original,Translation=Get("translation"),Key=Get("key"),Context=Get("context"),Confidence=Get("confidence")};
            if(t.Key.Length==0)t.Key=TextExtractor.Key(original);
            if(t.Confidence.Length==0)t.Confidence="imported";
            string sources=Get("sources");
            if(sources.Length>0){try{t.Sources=JsonSerializer.Deserialize<List<string>>(sources)??[];if(t.Sources.Any(s=>s==null))throw new JsonException();}catch(JsonException){throw new InvalidDataException($"CSV 第 {n+1} 条记录的 sources 需要 JSON 字符串数组。");}}
            string obsolete=Get("obsolete");if(obsolete.Length>0&&obsolete!="0"&&obsolete!="1"&&!bool.TryParse(obsolete,out _))throw new InvalidDataException($"CSV 第 {n+1} 条记录的 obsolete 值无效。");
            t.Obsolete=obsolete=="1"||obsolete.Equals("true",StringComparison.OrdinalIgnoreCase);terms.Add(t);
        }
        if(!collapse)return new(terms,table.Encoding,table.Delimiter);
        var result=new List<Term>();
        foreach(var group in terms.GroupBy(t=>t.Original,StringComparer.Ordinal))
        {
            var translations=group.Select(t=>t.Translation).Where(s=>s.Length>0).Distinct(StringComparer.Ordinal).ToArray();
            if(translations.Length>1)throw new InvalidDataException("同一原文存在不同译文："+group.Key);
            var term=group.First();term.Translation=translations.FirstOrDefault()??"";result.Add(term);
        }
        return new(result,table.Encoding,table.Delimiter);
    }
    public static void Write(string path,IEnumerable<Term> terms)
    {
        var rows=terms.ToList();
        if(!Path.GetExtension(path).Equals(".csv",StringComparison.OrdinalIgnoreCase)){Files.Save(path,rows);return;}
        static string Quote(string s)=>"\""+s.Replace("\"","\"\"")+"\"";
        var text=new StringBuilder().Append(string.Join(',',Columns)).Append("\r\n");
        foreach(var t in rows)text.Append(string.Join(',',new[]{t.Key,t.Original,t.Translation,t.Context,t.Confidence,JsonSerializer.Serialize(t.Sources),t.Obsolete?"true":"false"}.Select(Quote))).Append("\r\n");
        Files.Write(path,text.ToString(),new UTF8Encoding(true));
    }
    public static CsvTable ReadCsv(string path,string encoding="auto",string delimiter="auto")
    {
        if(new FileInfo(path).Length>128*1024*1024)throw new InvalidDataException("词表超过 128 MiB。");
        var bytes=File.ReadAllBytes(path);
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        string selected=encoding.ToLowerInvariant(),detected="";int offset=0;
        if(bytes.AsSpan().StartsWith(new byte[]{0xEF,0xBB,0xBF})){detected="utf-8";offset=3;}
        else if(bytes.AsSpan().StartsWith(new byte[]{0xFF,0xFE,0,0})){detected="utf-32le";offset=4;}
        else if(bytes.AsSpan().StartsWith(new byte[]{0,0,0xFE,0xFF})){detected="utf-32be";offset=4;}
        else if(bytes.AsSpan().StartsWith(new byte[]{0xFF,0xFE})){detected="utf-16le";offset=2;}
        else if(bytes.AsSpan().StartsWith(new byte[]{0xFE,0xFF})){detected="utf-16be";offset=2;}
        if(selected is "gbk" or "gb2312")selected="gb18030";
        if(selected!="auto"&&detected.Length>0&&selected!=detected)throw new InvalidDataException("所选编码与文件 BOM 不一致，请选择自动识别。 / Selected encoding differs from the file BOM; choose automatic detection.");
        Encoding Codec(string name)=>name switch{
            "utf-8"=>new UTF8Encoding(false,true),"utf-16le"=>new UnicodeEncoding(false,false,true),"utf-16be"=>new UnicodeEncoding(true,false,true),
            "utf-32le"=>new UTF32Encoding(false,false,true),"utf-32be"=>new UTF32Encoding(true,false,true),
            "gb18030"=>Encoding.GetEncoding(54936,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback),
            "windows-1252"=>Encoding.GetEncoding(1252,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback),
            _=>throw new InvalidDataException("CSV 编码选项无效。 / Invalid CSV encoding option.")};
        if(selected=="auto"){
            selected=detected.Length>0?detected:"utf-8";
            if(detected.Length==0&&bytes.Length>=8){
                int pairs=Math.Min(64,bytes.Length/2),even=0,odd=0;
                for(int i=0;i<pairs;i++){if(bytes[i*2]==0)even++;if(bytes[i*2+1]==0)odd++;}
                if(odd>=4&&odd>even*4)selected="utf-16le";
                else if(even>=4&&even>odd*4)selected="utf-16be";
            }
        }
        string text;
        try{text=Codec(selected).GetString(bytes,offset,bytes.Length-offset);}
        catch(DecoderFallbackException){
            if(encoding.Equals("auto",StringComparison.OrdinalIgnoreCase)&&detected.Length==0&&selected=="utf-8"){
                try{selected="gb18030";text=Codec(selected).GetString(bytes);}
                catch(DecoderFallbackException){throw new InvalidDataException("CSV 编码未识别，请选择实际编码或另存为 CSV UTF-8。 / CSV encoding was not recognized; select its encoding or save as CSV UTF-8.");}
            }else throw new InvalidDataException("CSV 与所选编码不符或文件已损坏，请检查编码。 / CSV does not match the selected encoding or is damaged.");
        }
        if(text.Contains('\0'))throw new InvalidDataException("CSV 含有空字符，请选择正确的 UTF-16 编码或另存为 CSV UTF-8。 / CSV contains NUL characters; select the correct UTF-16 encoding or save as CSV UTF-8.");
        int firstBreak=text.IndexOfAny(['\r','\n']);string firstLine=firstBreak<0?text:text[..firstBreak];
        char? declared=null;int firstPhysicalLine=1;
        if(firstLine.Length==5&&firstLine.StartsWith("sep=",StringComparison.OrdinalIgnoreCase)&&firstLine[4] is ',' or ';' or '\t'){
            declared=firstLine[4];int skip=firstBreak<0?text.Length:firstBreak+(text[firstBreak]=='\r'&&firstBreak+1<text.Length&&text[firstBreak+1]=='\n'?2:1);text=text[skip..];firstPhysicalLine=2;
        }
        char separator=delimiter.ToLowerInvariant() switch{"comma" or ","=>',',"semicolon" or ";"=>';',"tab"=> '\t',"auto"=>declared??DetectDelimiter(text),_=>throw new InvalidDataException("CSV 分隔符选项无效。 / Invalid CSV delimiter option.")};
        return new(Parse(text,separator,firstPhysicalLine,literalQuotes:true).ToList(),selected,separator switch{';'=>"semicolon",'\t'=>"tab",_=>"comma"});
    }
    static char DetectDelimiter(string text)
    {
        var counts=new Dictionary<char,int>{{',',0},{';',0},{'\t',0}};bool quoted=false;
        for(int i=0;i<text.Length;i++){
            char c=text[i];if(c=='"'){if(quoted&&i+1<text.Length&&text[i+1]=='"')i++;else quoted=!quoted;}
            else if(!quoted){if(c is '\r' or '\n')break;if(counts.ContainsKey(c))counts[c]++;}
        }
        return counts.OrderByDescending(pair=>pair.Value).First().Key;
    }
    // Delimiters inside quoted fields are literal. Only padding outside quotes is ignored.
    public static IEnumerable<List<string>> Parse(string text,char delimiter=',',int firstLine=1,bool literalQuotes=false)
    {
        if(delimiter is not (',' or ';' or '\t'))throw new ArgumentException("Invalid CSV delimiter.");
        var row=new List<string>();var field=new StringBuilder();bool quoted=false,closed=false,started=false;
        int line=firstLine,column=0;
        InvalidDataException Error(string zh,string en)=>new($"CSV 第 {line} 行、第 {column} 列：{zh} / CSV line {line}, column {column}: {en}");
        for(int i=0;i<text.Length;i++)
        {
            char c=text[i];column++;
            if(i==0&&c=='\uFEFF')continue;
            if(quoted){
                if(c=='"'){if(i+1<text.Length&&text[i+1]=='"'){field.Append('"');i++;column++;}else{quoted=false;closed=true;}}
                else{field.Append(c);if(c=='\r'||c=='\n'&&(i==0||text[i-1]!='\r')){line++;column=0;}}
                continue;
            }
            if(c==delimiter||c=='\r'||c=='\n'){
                row.Add(field.ToString());field.Clear();closed=false;started=false;
                if(c!=delimiter){if(c=='\r'&&i+1<text.Length&&text[i+1]=='\n')i++;line++;column=0;yield return row;row=[];}continue;
            }
            if(closed){if(c is ' ' or '\t')continue;throw Error("结束引号后有多余字符，请检查分隔符和双引号转义；这不是 BOM 编码错误。","Unexpected text after a closing quote; check the delimiter and double embedded quotes. This is not a BOM encoding error.");}
            if(c=='"'){
                if(started&&field.ToString().Any(ch=>ch is not (' ' or '\t'))){
                    // Spreadsheet writers may leave JSON or dialogue quotes inside unquoted fields.
                    // A quote only opens a CSV wrapper at the beginning of a field.
                    if(literalQuotes){field.Append(c);continue;}
                    throw Error("字段中的双引号需要按 CSV 规则包围或转义；这不是 BOM 编码错误。","Quote inside an unquoted field; wrap or escape the field. This is not a BOM encoding error.");
                }
                field.Clear();quoted=true;started=true;
            }else{started=true;field.Append(c);}
        }
        if(quoted)throw Error("字段引号未闭合，请检查跨行单元格和双引号。","Unclosed quoted field; check multiline cells and embedded quotes.");
        if(started||closed||row.Count>0){row.Add(field.ToString());yield return row;}
    }
}
