using System.IO;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

internal static class Program
{
 [STAThread] static void Main(string[] args)
 {
  var app = new Application();
  var view = new WebView2 { DefaultBackgroundColor = System.Drawing.Color.FromArgb(16,16,16) };
  var window = new Window { Width = 1000, Height = 620, Content = view, WindowStyle = WindowStyle.None, ShowActivated = false, ShowInTaskbar = false, Left = -5000, Top = -5000 };
  window.Loaded += async (_,_) => {
   try {
    var env = await CoreWebView2Environment.CreateAsync(null,Path.GetFullPath(args[2]));
    await view.EnsureCoreWebView2Async(env);
    view.CoreWebView2.SetVirtualHostNameToFolderMapping("trucksense.local",Path.GetFullPath(args[0]),CoreWebView2HostResourceAccessKind.DenyCors);
    view.CoreWebView2.WebMessageReceived += async (_,e) => {
     if(!e.WebMessageAsJson.Contains("ready"))return;
     await view.CoreWebView2.ExecuteScriptAsync("document.querySelector('.tools').remove();document.querySelector('.credit').remove();document.querySelector('.hint').remove();");
     await Task.Delay(750);
     using(var stream=File.Create(args[1]))await view.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream);
     view.Dispose(); app.Shutdown(0);
    };
    view.CoreWebView2.Navigate("https://trucksense.local/index.html");
   }catch(Exception ex){File.WriteAllText(args[1]+".error",ex.ToString());app.Shutdown(1);}
  };
  app.Run(window);
 }
}
