// Just enough HLSL for clang++ to compile the shader's own include files on a Mac (see preview.sh).
#include <cmath>
#include <string>
#include <type_traits>
#include <cstdio>
#include <cstdlib>
#include <vector>
#include <algorithm>
typedef float half; typedef float float2 __attribute__((ext_vector_type(2))); typedef float float3 __attribute__((ext_vector_type(3))); typedef float float4 __attribute__((ext_vector_type(4)));
typedef float2 half2; typedef float3 half3; typedef float4 half4;
static inline float operator""_h(long double v){return (float)v;} static inline float operator""h(long double v){return (float)v;}
#define EL(T,N) static inline T frac(T a){T r;for(int i=0;i<N;i++)r[i]=a[i]-floorf(a[i]);return r;} static inline T floor(T a){T r;for(int i=0;i<N;i++)r[i]=floorf(a[i]);return r;} static inline float dot(T a,T b){float r=0;for(int i=0;i<N;i++)r+=a[i]*b[i];return r;} static inline T lerp(T a,T b,float t){return a+(b-a)*t;} static inline T saturate(T a){T r;for(int i=0;i<N;i++)r[i]=std::min(1.f,std::max(0.f,(float)a[i]));return r;} static inline T abs(T a){T r;for(int i=0;i<N;i++)r[i]=fabsf(a[i]);return r;} static inline T max(T a,T b){T r;for(int i=0;i<N;i++)r[i]=std::max((float)a[i],(float)b[i]);return r;} static inline T sin(T a){T r;for(int i=0;i<N;i++)r[i]=sinf(a[i]);return r;}
EL(float2,2) EL(float3,3) EL(float4,4)
#define SC template<class A,class=typename std::enable_if<std::is_arithmetic<A>::value>::type>
#define SC2 template<class A,class B,class=typename std::enable_if<std::is_arithmetic<A>::value&&std::is_arithmetic<B>::value>::type>
#define SC3 template<class A,class B,class C,class=typename std::enable_if<std::is_arithmetic<A>::value&&std::is_arithmetic<B>::value&&std::is_arithmetic<C>::value>::type>
SC float frac(A a){return (float)(a-std::floor((double)a));} SC float saturate(A a){return (float)std::min(1.,std::max(0.,(double)a));} SC2 float step(A e,B x){return x>=e?1.f:0.f;} SC3 float lerp(A a,B b,C t){return (float)(a+(b-a)*t);}
SC3 float smoothstep(A a,B b,C x){float t=saturate((x-a)/(b-a));return t*t*(3-2*t);} SC2 float max(A a,B b){return (float)std::max((double)a,(double)b);} SC2 float min(A a,B b){return (float)std::min((double)a,(double)b);} SC3 float clamp(A v,B a,C b){return (float)std::min((double)b,std::max((double)a,(double)v));}
static inline float3 cross(float3 a,float3 b){return a.yzx*b.zxy-a.zxy*b.yzx;} static inline float length(float2 a){return sqrtf(dot(a,a));} static inline float length(float3 a){return sqrtf(dot(a,a));}
static inline float3 normalize(float3 a){return a/length(a);}
struct Tex{int w=0,h=0,n=4;bool point=false,clampUv=false;std::vector<float>d;
  float4 at(int x,int y)const{if(clampUv){x=std::min(w-1,std::max(0,x));y=std::min(h-1,std::max(0,y));}else{x=((x%w)+w)%w;y=((y%h)+h)%h;}const float*p=&d[(size_t)(y*w+x)*4];return float4{p[0],p[1],p[2],p[3]};}
  // uv origin bottom left, as in Unity; row 0 of d is the TOP row of the picture (flip = false: row 0 is v 0, as SetPixels)
  bool flip=true; float4 get(float2 uv)const{float x=uv.x*w,y=(flip?1-uv.y:uv.y)*h;if(point)return at((int)floorf(x),(int)floorf(y));x-=.5f;y-=.5f;int i=(int)floorf(x),j=(int)floorf(y);float a=x-i,b=y-j;return (at(i,j)*(1-a)+at(i+1,j)*a)*(1-b)+(at(i,j+1)*(1-a)+at(i+1,j+1)*a)*b;}
  void load(const char*f,int W,int H){w=W;h=H;d.resize((size_t)W*H*4);FILE*p=fopen(f,"rb");if(!p||fread(d.data(),4,d.size(),p)!=d.size()){printf("cannot read %s\n",f);exit(2);}fclose(p);}};
#define SAMPLE_TEXTURE2D(t,s,uv) (t).get(uv)
#define SAMPLE_TEXTURE2D_BIAS(t,s,uv,b) (t).get(uv)
#define SAMPLE_TEXTURE2D_LOD(t,s,uv,l) (t).get(uv)
#define SAMPLE_TEXTURE2D_GRAD(t,s,uv,dx,dy) (t).get(uv)
static inline float SRGBToLinear1(float c){return c<=.04045f?c/12.92f:powf((c+.055f)/1.055f,2.4f);} static inline half3 SRGBToLinear(half3 c){return half3{SRGBToLinear1(c.x),SRGBToLinear1(c.y),SRGBToLinear1(c.z)};}
