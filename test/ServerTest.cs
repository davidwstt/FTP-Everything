// Liga só o servidor (sem janela, sem firewall) para os testes automáticos.
using System;
using System.Threading;
namespace FtpEverything
{
    static class ServerTest
    {
        static void Main(string[] a)
        {
            Log.Line += (lv, l) => Console.WriteLine(l);
            var s = new FtpServer { Root = a[0], Port = int.Parse(a[1]), AllowWrite = a.Length > 2 && a[2] == "write" };
            s.Start();
            Console.WriteLine("PRONTO");
            Thread.Sleep(Timeout.Infinite);
        }
    }
}
