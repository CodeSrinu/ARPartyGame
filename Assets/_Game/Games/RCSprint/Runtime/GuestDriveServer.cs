using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.IO;
using System.Diagnostics;

namespace ARParty.Games.RCSprint
{
    // Optional, trusted local Wi-Fi only. No Unity calls on the socket thread.
    public sealed class LocalDriveLink : IDisposable
    {
        readonly TcpListener server;
        readonly string page, pin;
        readonly object gate = new();
        readonly Stopwatch clock = Stopwatch.StartNew();
        volatile bool stopped;
        long received = -10000;
        string owner;
        int steer, throttle;
        public volatile string Snapshot = "{}";
        public string Address { get; }
        public string Invite => Address + "   PIN " + pin;

        public static IPAddress LocalAddress()
        {
            foreach (var nic in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                foreach (var entry in nic.GetIPProperties().UnicastAddresses)
                {
                    var ip=entry.Address;
                    if (ip.AddressFamily!=AddressFamily.InterNetwork) continue;
                    var b=ip.GetAddressBytes();
                    if ((b[0]==192 && b[1]==168) || b[0]==10 || (b[0]==172 && b[1]>=16 && b[1]<=31)) return ip;
                }
            }
            throw new InvalidOperationException("Join a local Wi-Fi network first");
        }

        public LocalDriveLink(IPAddress ip, string html, string code, int port=8181)
        {
            page=html;
            pin=code;
            server=new TcpListener(ip,port);
            server.Start(4);
            Address="http://"+server.LocalEndpoint;
            new Thread(Serve){IsBackground=true,Name="RC guest"}.Start();
        }

        public bool Read(out int x,out int z)
        {
            lock(gate)
            {
                long age=clock.ElapsedMilliseconds-received;
                x=age<300 ? steer : 0;
                z=age<300 ? throttle : 0;
                return !stopped && age<3000;
            }
        }

        void Serve()
        {
            while(!stopped)
            {
                try
                {
                    using var client=server.AcceptTcpClient();
                    client.ReceiveTimeout=500;
                    client.SendTimeout=500;
                    client.NoDelay=true;
                    using var stream=client.GetStream();
                    var request=new byte[4096];
                    int n=0;
                    long start=clock.ElapsedMilliseconds;
                    while(n<request.Length && clock.ElapsedMilliseconds-start<600)
                    {
                        int size=stream.Read(request,n,request.Length-n);
                        if(size<=0) break;
                        n+=size;
                        string header=Encoding.ASCII.GetString(request,0,n);
                        if(!header.Contains("\r\n\r\n")) continue;
                        var parts=header.Split(' ');
                        string body="Denied", status="403 Forbidden", type="text/plain";
                        if(parts.Length>=3 && parts[0]=="GET" && parts[1]=="/")
                        {
                            status="200 OK"; body=page; type="text/html";
                        }
                        else if(parts.Length>=3 && parts[0]=="POST" && Accept(parts[1]))
                        {
                            status="200 OK"; body=Snapshot; type="application/json";
                        }
                        var bytes=Encoding.UTF8.GetBytes(body);
                        var meta=Encoding.ASCII.GetBytes("HTTP/1.1 "+status+"\r\nContent-Type: "+type+"; charset=utf-8\r\nCache-Control: no-store\r\nConnection: close\r\nContent-Length: "+bytes.Length+"\r\n\r\n");
                        stream.Write(meta,0,meta.Length);
                        stream.Write(bytes,0,bytes.Length);
                        break;
                    }
                }
                catch(SocketException) { if(!stopped) Thread.Sleep(20); }
                catch(IOException) {}
                catch(ObjectDisposedException) { return; }
                catch(InvalidOperationException) { return; }
            }
        }

        bool Accept(string path)
        {
            var f=path.Split('/');
            if(f.Length!=6 || f[1]!="drive" || f[2]!=pin || !Guid.TryParseExact(f[3],"N",out _) ||
                !int.TryParse(f[4],out int x) || !int.TryParse(f[5],out int z) ||
                x < -1 || x > 1 || z < -1 || z > 1) return false;
            lock(gate)
            {
                if(clock.ElapsedMilliseconds-received<3000 && owner!=f[3]) return false;
                owner=f[3]; steer=x; throttle=z; received=clock.ElapsedMilliseconds;
                return true;
            }
        }

        public void Dispose()
        {
            if (stopped) return;
            stopped=true;
            server.Stop();
        }
    }
}
