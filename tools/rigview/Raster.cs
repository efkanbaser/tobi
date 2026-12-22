using System; using System.Collections.Generic; using System.Threading.Tasks; using Godot;
namespace Tobi;
// Software renderer for skinned layers: premultiplied, bilinear, one mip level chosen from the scale.
sealed class Raster
{
    public readonly int W,H; public readonly float[] Frame; readonly float[] tmp; 
    sealed class Tex{public int W,H,Mip; public float[] P;}
    readonly Dictionary<string,Tex> tex=new();
    public Raster(int w,int h){W=w;H=h;Frame=new float[w*h*3];tmp=new float[w*h*4];}
    public void Prepare(RigData d,float k){
        int mip=0; while((1<<(mip+1))*k<=1.05f) mip++;
        foreach(var l in d.Layers.Values){ int s=1<<mip; int w=(l.Width+s-1)/s,h=(l.Height+s-1)/s; var p=new float[w*h*4];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){float r=0,g=0,b=0,al=0;int n=0;
                for(int yy=y*s;yy<Math.Min(l.Height,y*s+s);yy++)for(int xx=x*s;xx<Math.Min(l.Width,x*s+s);xx++){int i=(yy*l.Width+xx)*4;float aa=l.Rgba[i+3]/255f;r+=l.Rgba[i]*aa;g+=l.Rgba[i+1]*aa;b+=l.Rgba[i+2]*aa;al+=aa;n++;}
                n=s*s; int o=(y*w+x)*4;p[o]=r/n;p[o+1]=g/n;p[o+2]=b/n;p[o+3]=al/n;}
            tex[l.Name]=new Tex{W=w,H=h,Mip=s,P=p};}
    }
    public void Clear(float r,float g,float b){for(int i=0;i<Frame.Length;i+=3){Frame[i]=r;Frame[i+1]=g;Frame[i+2]=b;}}
    public void Line(int y,float r,float g,float b){if(y<0||y>=H)return;for(int x=0;x<W;x++){int i=(y*W+x)*3;Frame[i]=r;Frame[i+1]=g;Frame[i+2]=b;}}
    public void Rect(int x0,int y0,int w,int h,float r,float g,float b,float a=1){for(int y=Math.Max(0,y0);y<Math.Min(H,y0+h);y++)for(int x=Math.Max(0,x0);x<Math.Min(W,x0+w);x++){int i=(y*W+x)*3;Frame[i]+=(r-Frame[i])*a;Frame[i+1]+=(g-Frame[i+1])*a;Frame[i+2]+=(b-Frame[i+2])*a;}}
    public void Seg(Vector2 a,Vector2 b,float r,float g,float bl){int n=(int)Math.Max(1,a.DistanceTo(b));for(int i=0;i<=n;i++){var p=a.Lerp(b,i/(float)n);Rect((int)p.X-1,(int)p.Y-1,2,2,r,g,bl);}}
    public void Layer(RigSkinnedLayer L,Vector2 origin,int srcW,int srcH,float alpha=1){
        var t=tex[L.Name]; int minX=W,minY=H,maxX=-1,maxY=-1;
        foreach(var p in L.Screen){int x=(int)Math.Floor(p.X+origin.X),y=(int)Math.Floor(p.Y+origin.Y);minX=Math.Min(minX,x);minY=Math.Min(minY,y);maxX=Math.Max(maxX,x+1);maxY=Math.Max(maxY,y+1);}
        minX=Math.Max(0,minX);minY=Math.Max(0,minY);maxX=Math.Min(W-1,maxX);maxY=Math.Min(H-1,maxY); if(minX>maxX||minY>maxY)return;
        for(int y=minY;y<=maxY;y++)Array.Clear(tmp,(y*W+minX)*4,(maxX-minX+1)*4);
        for(int i=0;i+2<L.Indices.Length;i+=3) Tri(L,t,L.Indices[i],L.Indices[i+1],L.Indices[i+2],origin,srcW,srcH);
        for(int y=minY;y<=maxY;y++)for(int x=minX;x<=maxX;x++){int o=(y*W+x)*4;float al=tmp[o+3]*alpha;if(al<=0)continue;int f=(y*W+x)*3;for(int c=0;c<3;c++)Frame[f+c]=tmp[o+c]*alpha+Frame[f+c]*(1-al);}
    }
    void Tri(RigSkinnedLayer L,Tex t,int ia,int ib,int ic,Vector2 or,int sw,int sh){
        Vector2 a=L.Screen[ia]+or,b=L.Screen[ib]+or,c=L.Screen[ic]+or; float area=(b.X-a.X)*(c.Y-a.Y)-(b.Y-a.Y)*(c.X-a.X); if(Math.Abs(area)<1e-6f)return;
        int x0=Math.Max(0,(int)Math.Floor(Math.Min(a.X,Math.Min(b.X,c.X)))),x1=Math.Min(W-1,(int)Math.Ceiling(Math.Max(a.X,Math.Max(b.X,c.X))));
        int y0=Math.Max(0,(int)Math.Floor(Math.Min(a.Y,Math.Min(b.Y,c.Y)))),y1=Math.Min(H-1,(int)Math.Ceiling(Math.Max(a.Y,Math.Max(b.Y,c.Y))));
        Vector2 ua=L.Uvs[ia],ub=L.Uvs[ib],uc=L.Uvs[ic]; const float e=0f; // pixels on a shared edge may only be drawn once: every triangle blends, like in the engine
        for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){float px=x+.5f,py=y+.5f;
            float w1=((px-a.X)*(c.Y-a.Y)-(py-a.Y)*(c.X-a.X))/area,w2=((b.X-a.X)*(py-a.Y)-(b.Y-a.Y)*(px-a.X))/area,w0=1-w1-w2; if(w0<e||w1<e||w2<e)continue;
            float u=(ua.X*w0+ub.X*w1+uc.X*w2)*sw/t.Mip-.5f,v=(ua.Y*w0+ub.Y*w1+uc.Y*w2)*sh/t.Mip-.5f;
            int ux=(int)Math.Floor(u),vy=(int)Math.Floor(v);float fx=u-ux,fy=v-vy;int o=(y*W+x)*4;float va=L.Colors[ia].A*w0+L.Colors[ib].A*w1+L.Colors[ic].A*w2;
            int X0=Math.Clamp(ux,0,t.W-1),X1=Math.Clamp(ux+1,0,t.W-1),Y0=Math.Clamp(vy,0,t.H-1),Y1=Math.Clamp(vy+1,0,t.H-1);
            float under=0;
            for(int k=3;k>=0;k--){float p=t.P[(Y0*t.W+X0)*4+k]*(1-fx)+t.P[(Y0*t.W+X1)*4+k]*fx,q=t.P[(Y1*t.W+X0)*4+k]*(1-fx)+t.P[(Y1*t.W+X1)*4+k]*fx;float now=(p*(1-fy)+q*fy)*va;if(k==3)under=1-now;tmp[o+k]=now+tmp[o+k]*under;}}
    }
}
