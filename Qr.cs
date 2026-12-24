using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// QR Model 2, version 4, error correction M (two 32+18 blocks), byte mode.
public static class Qr {
    const int N=33;
    static int Multiply(int a,int b) {
        int c=0;
        for(;b>0;b>>=1) {
            if((b&1)!=0) c^=a;
            a<<=1;
            if(a>=256) a^=0x11d;
        }
        return c;
    }
    static int[] Encode(string url) {
        byte[] raw=Encoding.ASCII.GetBytes(url);
        if(raw.Length>62) throw new ArgumentOutOfRangeException();
        int[] data=new int[64];
        data[0]=64|(raw.Length>>4); data[1]=(raw.Length&15)<<4;
        for(int i=0;i<raw.Length;i++) {
            data[i+1]|=raw[i]>>4;
            data[i+2]=(raw[i]&15)<<4;
        }
        for(int j=raw.Length+2,k=0;j<64;j++,k++) data[j]=k%2==0?236:17;
        int[] gen=new int[19]; gen[0]=1;
        for(int i=0,a=1;i<18;i++,a=Multiply(a,2))
            for(int j=i+1;j>0;j--) gen[j]^=Multiply(gen[j-1],a);
        int[] result=new int[100];
        for(int b=0;b<2;b++) {
            int[] p=new int[50];
            Array.Copy(data,b*32,p,0,32);
            for(int i=0;i<32;i++) {
                result[2*i+b]=data[32*b+i];
                for(int j=1;j<=18;j++) p[i+j]^=Multiply(p[i],gen[j]);
            }
            for(int j=32;j<50;j++) result[j*2+b]=p[j];
        }
        return result;
    }
    static bool Flip(int n,int x,int y) {
        switch(n) {
            case 0:return (x+y)%2==0;
            case 1:return y%2==0;
            case 2:return x%3==0;
            case 3:return (x+y)%3==0;
            case 4:return (y/2+x/3)%2==0;
            case 5:return x*y%2+x*y%3==0;
            case 6:return (x*y%2+x*y%3)%2==0;
            default:return ((x+y)%2+x*y%3)%2==0;
        }
    }
    static int[,] Matrix(int[] data,int mask) {
        int[,] m=new int[N,N];
        for(int y=0;y<N;y++) for(int x=0;x<N;x++) m[y,x]=-1;
        for(int i=0;i<N;i++) m[6,i]=m[i,6]=1-i%2;
        for(int i=0;i<3;i++) {
            int cx=i==1?29:3, cy=i==2?29:3;
            for(int x=0;x<N;x++) for(int y=0;y<N;y++) {
                int r=Math.Max(Math.Abs(cx-x),Math.Abs(cy-y));
                if(r<=4) m[y,x]=(r==2||r==4)?0:1;
            }
        }
        for(int y=-2;y<=2;y++) for(int x=-2;x<=2;x++)
            m[y+26,x+26]=Math.Max(Math.Abs(x),Math.Abs(y))==1?0:1;
        int rem=mask;
        for(int i=0;i<10;i++) rem=(rem<<1)^((rem>>9)*0x537);
        int bits=((mask<<10)|rem)^0x5412;
        for(int i=0;i<15;i++) {
            int v=(bits>>i)&1;
            if(i<8) m[i<6?i:i+1,8]=v; else m[8,i==8?7:14-i]=v;
            if(i<8) m[8,N-1-i]=v; else m[N-15+i,8]=v;
        }
        m[N-8,8]=1;
        int k=0,dir=-1;
        for(int right=N-1;right>0;right-=2) {
            if(right==6) right--;
            for(int t=0;t<N;t++) {
                int y=dir<0?N-1-t:t;
                for(int x=right;x>right-2;x--) if(m[y,x]<0) {
                    int value=k<800?(data[k/8]>>(7-k%8))&1:0;
                    m[y,x]=value^(Flip(mask,x,y)?1:0); k++;
                }
            }
            dir=-dir;
        }
        return m;
    }
    static int Score(int[,] m) {
        int s=0,dark=0;
        for(int i=0;i<N;i++) for(int a=0;a<2;a++) {
            int prev=-1,run=0,pat=0;
            for(int j=0;j<N;j++) {
                int v=a==0?m[i,j]:m[j,i];
                if(a==0) {
                    dark+=v;
                    if(i>0&&j>0&&v==m[i-1,j]&&v==m[i,j-1]&&v==m[i-1,j-1]) s+=3;
                }
                run=v==prev?run+1:1; prev=v;
                s+=run==5?3:run>5?1:0;
                pat=((pat<<1)|v)&2047;
                if(j>=10&&(pat==0x5d0||pat==0x05d)) s+=40;
            }
        }
        return s+Math.Abs(dark*20-10*N*N)/(N*N)*10;
    }
    public static BitmapSource Draw(string url) {
        int[] bytes=Encode(url);
        int[,] best=null; int min=int.MaxValue;
        for(int i=0;i<8;i++) {
            int[,] m=Matrix(bytes,i); int s=Score(m);
            if(s<min) {min=s;best=m;}
        }
        const int W=(N+8)*12;
        var pixels=new byte[W*W];
        for(int y=0;y<W;y++) for(int x=0;x<W;x++) {
            int r=y/12-4,c=x/12-4;
            pixels[y*W+x]=(byte)(r>=0&&c>=0&&r<N&&c<N&&best[r,c]==1?9:255);
        }
        var bmp=BitmapSource.Create(W,W,96,96,PixelFormats.Gray8,null,pixels,W);
        bmp.Freeze(); return bmp;
    }
}
