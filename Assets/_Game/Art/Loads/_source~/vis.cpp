// vis P.f32 T.i32 nCorners nTris views.f32 nViews px out: how many pixels of each triangle are seen, summed over the views (orthographic, facing side only), and the best single view
#include <cstdio>
#include <vector>
#include <cmath>
#include <algorithm>
#include <cstdlib>
int main(int c,char**a){int n=atoi(a[3]),t=atoi(a[4]),nv=atoi(a[6]);float px=atof(a[7]);std::vector<float>P(n*3),V(nv*3);std::vector<int>T(t*3);FILE*f=fopen(a[1],"rb");fread(P.data(),4,P.size(),f);fclose(f);f=fopen(a[2],"rb");fread(T.data(),4,T.size(),f);fclose(f);f=fopen(a[5],"rb");fread(V.data(),4,V.size(),f);fclose(f);
 std::vector<float>S(t),B(t);const int N=400;std::vector<float>Z(N*N);std::vector<int>I(N*N);std::vector<float>q(n*3);
 for(int v=0;v<nv;v++){float d[3]={V[v*3],V[v*3+1],V[v*3+2]};float l=hypotf(d[0],d[2]);float r[3]={d[2]/l,0,-d[0]/l};float u[3]={d[1]*r[2]-d[2]*r[1],d[2]*r[0]-d[0]*r[2],d[0]*r[1]-d[1]*r[0]};
  for(int i=0;i<n;i++){float*p=&P[i*3];float y=p[1]-1;q[i*3]=(p[0]*r[0]+p[2]*r[2])*px+N/2;q[i*3+1]=(p[0]*u[0]+y*u[1]+p[2]*u[2])*px+N/2;q[i*3+2]=p[0]*d[0]+y*d[1]+p[2]*d[2];}
  std::fill(Z.begin(),Z.end(),1e9f);std::fill(I.begin(),I.end(),-1);
  for(int k=0;k<t;k++){float*A=&q[T[k*3]*3],*b=&q[T[k*3+1]*3],*C=&q[T[k*3+2]*3];float ar=(b[0]-A[0])*(C[1]-A[1])-(C[0]-A[0])*(b[1]-A[1]);if(ar>=-1e-9f)continue;
   int x0=std::max(0,(int)std::min({A[0],b[0],C[0]})),x1=std::min(N-1,(int)std::max({A[0],b[0],C[0]})+1),y0=std::max(0,(int)std::min({A[1],b[1],C[1]})),y1=std::min(N-1,(int)std::max({A[1],b[1],C[1]})+1);
   for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){float X=x+.5f,Y=y+.5f;float w0=((b[0]-X)*(C[1]-Y)-(C[0]-X)*(b[1]-Y))/ar,w1=((C[0]-X)*(A[1]-Y)-(A[0]-X)*(C[1]-Y))/ar,w2=1-w0-w1;if(w0<0||w1<0||w2<0)continue;float z=w0*A[2]+w1*b[2]+w2*C[2];if(z<Z[y*N+x]){Z[y*N+x]=z;I[y*N+x]=k;}}}
  std::vector<float>o(t);for(int i:I)if(i>=0)o[i]++;for(int k=0;k<t;k++){S[k]+=o[k];B[k]=std::max(B[k],o[k]);}}
 f=fopen(a[8],"wb");fwrite(S.data(),4,t,f);fwrite(B.data(),4,t,f);fclose(f);}
