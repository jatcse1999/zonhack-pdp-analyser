namespace PDP;
static class ClientLog {
 public static string Stage="Starting";
 public static string FilePath=>Path.Combine(Data.Home,"Logs","startup-"+DateTime.Today.ToString("yyyyMMdd")+".log");
 public static void Mark(string stage){
    Stage=stage;Write(stage);
 }
 public static void Error(Exception error){Write("ERROR at "+Stage+Environment.NewLine+error);}
 static void Write(string text){
    try{Directory.CreateDirectory(Path.GetDirectoryName(FilePath));File.AppendAllText(FilePath,DateTime.Now.ToString("O")+" "+text+Environment.NewLine);}
    catch{}
 }
 public static void Show(Exception error){
    Error(error);
    MessageBox.Show(Data.Err(error)+Environment.NewLine+Environment.NewLine+"Diagnostic log saved in "+FilePath,"ZonHack startup error",MessageBoxButtons.OK,MessageBoxIcon.Error);
 }
}

