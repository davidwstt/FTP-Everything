import com.davidwstt.ftpeverything.FtpServer;
import java.io.File;
/** Liga só o servidor, para os testes: ServerMain <pasta> <porta> [write] */
public class ServerMain {
    public static void main(String[] a) throws Exception {
        FtpServer s = new FtpServer(new File(a[0]), Integer.parseInt(a[1]));
        s.allowWrite = a.length > 2;
        s.start();
        if (s.port != Integer.parseInt(a[1])) throw new IllegalStateException("porta ocupada");
        System.out.println("PRONTO"); System.out.flush();
        Thread.sleep(Long.MAX_VALUE);
    }
}
