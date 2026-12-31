// Runs the ground shader's own code (CMWorldGroundPaint.hlsl, compiled as C++) over a rectangle of the map. See preview.sh.
#include "shim.h"
static inline float2 mk2(double a,double b){return float2{(float)a,(float)b};} static inline float3 mk3(double a,double b,double c){return float3{(float)a,(float)b,(float)c};}
#include "generated/functions.hlsl"
static Tex _FieldTex,_GrassTex,_StoneTex,_StoneIdTex,_DirtTex; static float4 _FieldRect={0,0,112,72};
static half3 Hex(float r,float g,float b){return SRGBToLinear(mk3(r,g,b)/255.0f);}
static float4 Field(float2 sim){return _FieldTex.get((sim-_FieldRect.xy)/_FieldRect.zw);}
static half _Polish2=getenv("POLISH2")?(half)atof(getenv("POLISH2")):(half)0;   // POLISH2=1: the second polish
static float4 _P2Court={9,36,11.5,0},_P2Garden={9.5,18,6.2,0},_P2TrackN={28,18,9.7,0},_P2TrackS={28,55.5,9.7,0},_P2Fight={56,40,14,0},_P2FightEgg={56,9,8,0};   // WorldPolish2.cs
static float PixelU=1.f/73; static float CMPixel(float2){return PixelU;}   // set from the picture size below
#include "generated/paint.hlsl"
#include "generated/corrupt.hlsl"
#include "generated/marks.hlsl"
static half3 Grade(half3 c,const float*g){float l=dot(c,mk3(.2126,.7152,.0722)); if(l<1e-5f)return c; float l2=max(0,g[3]+(l-g[3])*(1-g[1])); half3 c1=c*(l2/l); half3 m=mk3(l2,l2,l2); half3 c2=m+(c1-m)*(1+g[2]); return max(c2,mk3(0,0,0))*(1+g[0]);}
static Tex _Marks;
static half3 Marked(half3 c,float2 at,float4 m){ float2 w=mk2(at.x,-at.y); half a=CMSpoiltShare(w),b=CMStainShare(w); if(a+b>.01f) c=CMCorruptGround(c,at,a,b,3.0f,_Polish2); if(m.y>.02f) c=CMPool(c,at,m.y,3.0f); return c; }
int main(int n,char**a){ // out.raw x0 z0 x1 z1 res value contrast saturation pivot
  std::string d=a[1]; auto L=[&](Tex&t,const char*f,int w,int h){t.load((d+f).c_str(),w,h);}; L(_FieldTex,"field_painted.raw",448,288); _FieldTex.flip=false; _FieldTex.clampUv=true;
  L(_GrassTex,"ground_grass.raw",1024,1024); L(_StoneTex,"ground_stone.raw",1024,1024); L(_DirtTex,"ground_dirt.raw",1024,1024); L(_StoneIdTex,"ground_stone_id.raw",512,512); _StoneIdTex.point=true;
  bool marks=false,sheet=false;
  auto disc=[&](const char*name,float4&v){ float a,b,c,e; const char*t=getenv(name); if(t&&sscanf(t,"%f,%f,%f,%f",&a,&b,&c,&e)==4){v=float4{a,b,c,e};marks=true;} };
  disc("SPOILT",_CMSpoilt); disc("STAIN",_CMStain);
  if(FILE*t=fopen((d+"marks.raw").c_str(),"rb")){fclose(t);marks=sheet=true;L(_Marks,"marks.raw",448,288);_Marks.flip=false;_Marks.clampUv=true;}
  float x0=atof(a[3]),z0=atof(a[4]),x1=atof(a[5]),z1=atof(a[6]),res=atof(a[7]); PixelU=1/res; float g[4]={(float)atof(a[8]),(float)atof(a[9]),(float)atof(a[10]),(float)atof(a[11])}; int W=(int)((x1-x0)*res),H=(int)((z1-z0)*res); std::vector<float> o((size_t)W*H*3);
  for(int j=0;j<H;j++)for(int i=0;i<W;i++){ CMGroundPaint p=CMPaintGround(mk2(x0+(i+.5)/res,z0+(j+.5)/res)); float2 at=mk2(x0+(i+.5)/res,z0+(j+.5)/res); half3 c=Grade(p.flatColor,g)*p.paint; if(marks){float4 m={0,0,0,0}; if(sheet)m=_Marks.get((at-_FieldRect.xy)/_FieldRect.zw); c=Marked(c,at,m);} for(int k=0;k<3;k++)o[(size_t)(j*W+i)*3+k]=c[k]; }
  FILE*f=fopen(a[2],"wb"); fwrite(o.data(),4,o.size(),f); fclose(f); printf("%d %d\n",W,H); }
