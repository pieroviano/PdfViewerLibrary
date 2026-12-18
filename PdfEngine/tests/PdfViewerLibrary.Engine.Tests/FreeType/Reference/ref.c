#include <stdio.h>
#include <stdarg.h>
#include <string.h>
#include <ft2build.h>
#include FT_FREETYPE_H
#include FT_OUTLINE_H
#include FT_BBOX_H
#include FT_TRIGONOMETRY_H
#include FT_INTERNAL_CALC_H

static FILE* o;
static unsigned long rs = 12345;
static unsigned long rnd(void){ rs = rs*1103515245UL + 12345UL; return (rs>>8)&0xFFFFFF; }

static const long V[] = {0,1,-1,2,3,7,-7,63,64,-64,100,1000,-1000,0x8000,0x10000,-0x10000,46340,46341,0x7FFF,0x7FFFFFFF,
  -0x7FFFFFFF,0x12345678,-0x12345678,786432,100000,-100000,5,-5,33,12345,-54321, 0x40000000, 0x4000, 0xFFFF};
#define NV (int)(sizeof(V)/sizeof(V[0]))

static void calc(void){
  int i,j,k;
  fprintf(o,"public static readonly int[][] MulDiv = {\n");
  for(i=0;i<300;i++){ long a=V[rnd()%NV],b=V[rnd()%NV],c=V[rnd()%NV];
    fprintf(o,"  new int[]{%ld,%ld,%ld,%ld},\n",a,b,c,(long)FT_MulDiv(a,b,c)); }
  { long mn=-2147483647L-1; long t[][3]={{mn,1,1},{1,mn,1},{5,3,mn},{mn,mn,1},{0x7FFFFFFF,0x7FFFFFFF,1},{3,5,0},{-3,5,0},{1,1,2},{-1,1,2},{3,1,2},{-3,1,2},{5,1,2},{7,1,2},{1,1,3}};
    for(i=0;i<(int)(sizeof(t)/sizeof(t[0]));i++) fprintf(o,"  new int[]{%ld,%ld,%ld,%ld},\n",t[i][0],t[i][1],t[i][2],(long)FT_MulDiv(t[i][0],t[i][1],t[i][2])); }
  fprintf(o,"};\n");
  fprintf(o,"public static readonly int[][] MulDivNoRound = {\n");
  for(i=0;i<200;i++){ long a=V[rnd()%NV],b=V[rnd()%NV],c=V[rnd()%NV];
    fprintf(o,"  new int[]{%ld,%ld,%ld,%ld},\n",a,b,c,(long)FT_MulDiv_No_Round(a,b,c)); }
  fprintf(o,"};\n");
  fprintf(o,"public static readonly int[][] MulFix = {\n");
  for(i=0;i<300;i++){ long a=V[rnd()%NV],b=V[rnd()%NV];
    fprintf(o,"  new int[]{%ld,%ld,%ld},\n",a,b,(long)FT_MulFix(a,b)); }
  { long mn=-2147483647L-1; long t[][2]={{mn,1},{1,mn},{mn,mn},{0x8000,1},{-0x8000,1},{0x18000,1},{-0x18000,1},{32767,2},{1,0x8000},{1,0x7FFF}};
    for(i=0;i<(int)(sizeof(t)/sizeof(t[0]));i++) fprintf(o,"  new int[]{%ld,%ld,%ld},\n",t[i][0],t[i][1],(long)FT_MulFix(t[i][0],t[i][1])); }
  fprintf(o,"};\n");
  fprintf(o,"public static readonly int[][] DivFix = {\n");
  for(i=0;i<300;i++){ long a=V[rnd()%NV],b=V[rnd()%NV];
    fprintf(o,"  new int[]{%ld,%ld,%ld},\n",a,b,(long)FT_DivFix(a,b)); }
  { long mn=-2147483647L-1; long t[][2]={{1,0},{-1,0},{0,0},{1,3},{-1,3},{1,-3},{2,3},{0x7FFFFFFF,1},{mn,1},{1,mn},{5,2}};
    for(i=0;i<(int)(sizeof(t)/sizeof(t[0]));i++) fprintf(o,"  new int[]{%ld,%ld,%ld},\n",t[i][0],t[i][1],(long)FT_DivFix(t[i][0],t[i][1])); }
  fprintf(o,"};\n");
  fprintf(o,"public static readonly int[][] RoundCeilFloorFix = {\n");
  for(i=0;i<NV;i++){ long a=V[i]; fprintf(o,"  new int[]{%ld,%ld,%ld,%ld},\n",a,(long)FT_RoundFix(a),(long)FT_CeilFix(a),(long)FT_FloorFix(a)); }
  fprintf(o,"};\n");
  fprintf(o,"public static readonly int[][] SqrtFixed = {\n");
  { long t[]={0,1,2,3,4,100,0x10000,0x20000,0x40000,0x1000000,0x7FFFFFFF,12345678,-5,0x30000,65536*9,1000000,0x7FFE0000};
    for(i=0;i<(int)(sizeof(t)/sizeof(t[0]));i++) fprintf(o,"  new int[]{%ld,%ld},\n",t[i],(long)FT_SqrtFixed(t[i])); }
  fprintf(o,"};\n");
  fprintf(o,"public static readonly int[][] Corner = {\n");
  { long S[]={0,1,-1,3,-3,64,-64,100,-250,7,1000,-1000,0x7FFF,-0x7FFF};
    int n=sizeof(S)/sizeof(S[0]);
    for(i=0;i<400;i++){ long a=S[rnd()%n],b=S[rnd()%n],c=S[rnd()%n],d=S[rnd()%n];
      fprintf(o,"  new int[]{%ld,%ld,%ld,%ld,%d,%d},\n",a,b,c,d,(int)ft_corner_orientation(a,b,c,d),(int)ft_corner_is_flat(a,b,c,d)); } }
  fprintf(o,"};\n");
  fprintf(o,"public static readonly int[][] Matrix = {\n");
  { long M[][4]={{0x10000,0,0,0x10000},{0x20000,0x8000,-0x4000,0x18000},{0x10000,0x10000,0,0x10000},{0x0B505,-0xB505,0xB505,0xB505},{0,0,0,0},{0x10000,0x10000,0x10000,0x10000},{0x12345,-0x2345,0x7FFF,0x30000}};
    int n=sizeof(M)/sizeof(M[0]);
    for(i=0;i<n;i++) for(j=0;j<n;j++){
      FT_Matrix a={M[i][0],M[i][1],M[i][2],M[i][3]}, b={M[j][0],M[j][1],M[j][2],M[j][3]};
      FT_Matrix_Multiply(&a,&b);
      fprintf(o,"  new int[]{%ld,%ld,%ld,%ld,%ld,%ld,%ld,%ld,%ld,%ld,%ld,%ld},\n",M[i][0],M[i][1],M[i][2],M[i][3],M[j][0],M[j][1],M[j][2],M[j][3],(long)b.xx,(long)b.xy,(long)b.yx,(long)b.yy); }
    fprintf(o,"};\npublic static readonly int[][] MatrixInvert = {\n");
    for(i=0;i<n;i++){ FT_Matrix a={M[i][0],M[i][1],M[i][2],M[i][3]}; int e=FT_Matrix_Invert(&a);
      fprintf(o,"  new int[]{%ld,%ld,%ld,%ld,%d,%ld,%ld,%ld,%ld},\n",M[i][0],M[i][1],M[i][2],M[i][3],e,(long)a.xx,(long)a.xy,(long)a.yx,(long)a.yy); }
    fprintf(o,"};\npublic static readonly int[][] MatrixScaled = {\n");
    for(i=0;i<n;i++) for(j=0;j<n;j+=2){ FT_Matrix a={M[i][0],M[i][1],M[i][2],M[i][3]}, b={M[j][0],M[j][1],M[j][2],M[j][3]};
      FT_Vector v={100000,-70000}; FT_Vector w=v; FT_Matrix m=a;
      FT_Matrix_Multiply_Scaled(&a,&b,4); FT_Vector_Transform_Scaled(&w,&m,3);
      fprintf(o,"  new int[]{%ld,%ld,%ld,%ld,%ld,%ld,%ld,%ld,%ld,%ld,%ld,%ld,%ld,%ld},\n",M[i][0],M[i][1],M[i][2],M[i][3],M[j][0],M[j][1],M[j][2],M[j][3],(long)b.xx,(long)b.xy,(long)b.yx,(long)b.yy,(long)w.x,(long)w.y); }
  }
  fprintf(o,"};\n");
}

static const long A[] = {0,1,-1,0x10000,0x1E0000,0x2D0000,0x3C0000,0x5A0000,0x780000,0x870000,0xB40000,0x10E0000,0x1680000,
  -0x2D0000,-0x5A0000,-0xB40000,0x7FFF,0x123456,-0x1234567,0x1000000,-0x1000000,0x3FFFFFF,0x2000,0x4000,0x8000,0x17A,0x59FFFF,0x5A0001,0xB3FFFF,-0xB40001};
#define NA (int)(sizeof(A)/sizeof(A[0]))
static const long VX[][2] = {{0,0},{1,0},{0,1},{-1,0},{0,-1},{3,4},{-3,4},{3,-4},{-3,-4},{100,100},{0x10000,0},{1,1},{12345678,-8765432},{-1,-1},{0x7FFFFFF,1},
  {64*100,64*37},{-64*100,64*37},{7,-2},{1000000,999999},{5,0x7FFFFFFF/2},{0x40000000,0x40000000},{-0x7FFFFFFF,5}};
#define NVX (int)(sizeof(VX)/sizeof(VX[0]))

static void trig(void){
  int i,j;
  fprintf(o,"public static readonly int[][] CosSinTan = {\n");
  for(i=0;i<NA;i++) fprintf(o,"  new int[]{%ld,%ld,%ld,%ld},\n",A[i],(long)FT_Cos(A[i]),(long)FT_Sin(A[i]),(long)FT_Tan(A[i]));
  for(i=0;i<100;i++){ long a=(long)(rnd()<<8)-0x80000000L; a=(int)a; fprintf(o,"  new int[]{%ld,%ld,%ld,%ld},\n",a,(long)FT_Cos(a),(long)FT_Sin(a),(long)FT_Tan(a)); }
  fprintf(o,"};\npublic static readonly int[][] Atan2 = {\n");
  for(i=0;i<NVX;i++) fprintf(o,"  new int[]{%ld,%ld,%ld},\n",VX[i][0],VX[i][1],(long)FT_Atan2(VX[i][0],VX[i][1]));
  for(i=0;i<100;i++){ long x=(long)((int)(rnd()<<8))>>(rnd()%24), y=(long)((int)(rnd()<<8))>>(rnd()%24); fprintf(o,"  new int[]{%ld,%ld,%ld},\n",x,y,(long)FT_Atan2(x,y)); }
  fprintf(o,"};\npublic static readonly int[][] Unit = {\n");
  for(i=0;i<NA;i++){ FT_Vector v; FT_Vector_Unit(&v,A[i]); fprintf(o,"  new int[]{%ld,%ld,%ld},\n",A[i],(long)v.x,(long)v.y); }
  fprintf(o,"};\npublic static readonly int[][] Rotate = {\n");
  for(i=0;i<NVX;i++) for(j=0;j<NA;j+=3){ FT_Vector v={VX[i][0],VX[i][1]}; FT_Vector_Rotate(&v,A[j]); fprintf(o,"  new int[]{%ld,%ld,%ld,%ld,%ld},\n",VX[i][0],VX[i][1],A[j],(long)v.x,(long)v.y); }
  fprintf(o,"};\npublic static readonly int[][] Length = {\n");
  for(i=0;i<NVX;i++){ FT_Vector v={VX[i][0],VX[i][1]}; fprintf(o,"  new int[]{%ld,%ld,%ld},\n",VX[i][0],VX[i][1],(long)FT_Vector_Length(&v)); }
  fprintf(o,"};\npublic static readonly int[][] Polarize = {\n");
  for(i=0;i<NVX;i++){ FT_Vector v={VX[i][0],VX[i][1]}; FT_Fixed l=-777; FT_Angle a=-888; FT_Vector_Polarize(&v,&l,&a); fprintf(o,"  new int[]{%ld,%ld,%ld,%ld},\n",VX[i][0],VX[i][1],(long)l,(long)a); }
  fprintf(o,"};\npublic static readonly int[][] FromPolar = {\n");
  { long L[]={0,1,64,0x10000,-100,12345,0x7FFFFF}; int k;
    for(k=0;k<7;k++) for(j=0;j<NA;j+=2){ FT_Vector v; FT_Vector_From_Polar(&v,L[k],A[j]); fprintf(o,"  new int[]{%ld,%ld,%ld,%ld},\n",L[k],A[j],(long)v.x,(long)v.y); } }
  fprintf(o,"};\npublic static readonly int[][] AngleDiff = {\n");
  for(i=0;i<NA;i++) for(j=0;j<NA;j+=4) fprintf(o,"  new int[]{%ld,%ld,%ld},\n",A[i],A[j],(long)FT_Angle_Diff(A[i],A[j]));
  fprintf(o,"};\n");
}

/* ---- outlines ---- */
typedef struct { const char* name; int np, nc; FT_Vector p[32]; char t[32]; short c[8]; int flags; } OC;
static OC cases[] = {
 {"SquareCw",4,1,{{0,0},{0,640},{640,640},{640,0}},{1,1,1,1},{3},0},
 {"SquareCcw",4,1,{{0,0},{640,0},{640,640},{0,640}},{1,1,1,1},{3},0},
 {"AllConic",4,1,{{0,0},{640,0},{640,640},{0,640}},{0,0,0,0},{3},0},
 {"ConicFirstOnLast",5,1,{{320,0},{640,0},{640,640},{0,640},{0,0}},{0,0,0,0,1},{4},0},
 {"ConicArch",3,1,{{0,0},{320,640},{640,0}},{1,0,1},{2},0},
 {"CubicS",4,1,{{0,0},{0,800},{640,-800},{640,0}},{1,2,2,1},{3},0},
 {"CubicBulge",4,1,{{0,0},{-300,640},{900,640},{640,0}},{1,2,2,1},{3},0},
 {"Ring",8,2,{{0,0},{0,1280},{1280,1280},{1280,0},{320,320},{960,320},{960,960},{320,960}},{1,1,1,1,1,1,1,1},{3,7},0},
 {"RingPs",8,2,{{0,0},{1280,0},{1280,1280},{0,1280},{320,320},{320,960},{960,960},{960,320}},{1,1,1,1,1,1,1,1},{3,7},0},
 {"O",8,2,{{0,320},{320,640},{640,320},{320,0}, {160,320},{320,160},{480,320},{320,480}},{1,0,1,0, 1,0,1,0},{3,7},0},
 {"MixedGlyph",9,1,{{0,0},{100,0},{200,100},{300,200},{300,300},{200,500},{100,500},{0,400},{-50,200}},{1,1,0,1,2,2,1,0,0},{8},0},
 {"InvalidCubicFirst",3,1,{{0,0},{100,100},{200,0}},{2,1,1},{2},0},
 {"InvalidCubicPair",4,1,{{0,0},{100,100},{200,0},{300,0}},{1,2,1,1},{3},0},
 {"Neg",6,1,{{-640,-640},{-640,640},{0,1280},{640,640},{640,-640},{0,-1280}},{1,1,1,1,1,1},{5},0},
 {"Degenerate",2,1,{{0,0},{64,64}},{1,1},{1},0},
 {"Empty",0,0,{{0,0}},{0},{0},0},
 {"ConicsChain",6,1,{{0,0},{100,300},{300,300},{500,100},{600,0},{300,-100}},{1,0,0,0,1,0},{5},0},
};
#define NC (int)(sizeof(cases)/sizeof(cases[0]))

static char buf[8192]; static int bl;
static void bp(const char* f,...){ va_list a; va_start(a,f); bl += vsprintf(buf+bl,f,a); va_end(a); }
static int mv(const FT_Vector*to,void*u){ bp("M%ld,%ld ",(long)to->x,(long)to->y); return 0; }
static int lt(const FT_Vector*to,void*u){ bp("L%ld,%ld ",(long)to->x,(long)to->y); return 0; }
static int ct(const FT_Vector*c,const FT_Vector*to,void*u){ bp("Q%ld,%ld,%ld,%ld ",(long)c->x,(long)c->y,(long)to->x,(long)to->y); return 0; }
static int cu(const FT_Vector*c1,const FT_Vector*c2,const FT_Vector*to,void*u){ bp("C%ld,%ld,%ld,%ld,%ld,%ld ",(long)c1->x,(long)c1->y,(long)c2->x,(long)c2->y,(long)to->x,(long)to->y); return 0; }

static void outline_dump(const char* tag, FT_Outline* ol){
  int i; fprintf(o,"%s=new int[]{",tag); for(i=0;i<ol->n_points;i++) fprintf(o,"%ld,%ld,",(long)ol->points[i].x,(long)ol->points[i].y); fprintf(o,"}");
}

#include <stdarg.h>
static void outlines(void){
  int i,k;
  FT_Outline_Funcs fn; fn.move_to=mv; fn.line_to=lt; fn.conic_to=ct; fn.cubic_to=cu; fn.shift=0; fn.delta=0;
  fprintf(o,"public static readonly OutlineCase[] Outlines = {\n");
  for(i=0;i<NC;i++){
    OC* c=&cases[i]; FT_Outline ol; FT_BBox cb={0},bb={0}; int err,berr; FT_Orientation ori; FT_Vector pts[32]; char tags[32]; short cont[8];
    memcpy(pts,c->p,sizeof(pts)); memcpy(tags,c->t,sizeof(tags)); memcpy(cont,c->c,sizeof(cont));
    ol.n_points=c->np; ol.n_contours=c->nc; ol.points=pts; ol.tags=tags; ol.contours=cont; ol.flags=0;
    fprintf(o," new OutlineCase{ Name=\"%s\", Points=new int[]{",c->name);
    for(k=0;k<c->np;k++) fprintf(o,"%ld,%ld,",(long)c->p[k].x,(long)c->p[k].y);
    fprintf(o,"}, Tags=new int[]{"); for(k=0;k<c->np;k++) fprintf(o,"%d,",(int)c->t[k]);
    fprintf(o,"}, Contours=new int[]{"); for(k=0;k<c->nc;k++) fprintf(o,"%d,",(int)c->c[k]);
    fprintf(o,"},\n");
    FT_Outline_Get_CBox(&ol,&cb);
    fprintf(o,"   CBox=new int[]{%ld,%ld,%ld,%ld},\n",(long)cb.xMin,(long)cb.yMin,(long)cb.xMax,(long)cb.yMax);
    berr=FT_Outline_Get_BBox(&ol,&bb);
    fprintf(o,"   BBoxErr=%d, BBox=new int[]{%ld,%ld,%ld,%ld},\n",berr,(long)bb.xMin,(long)bb.yMin,(long)bb.xMax,(long)bb.yMax);
    bl=0; buf[0]=0; err=FT_Outline_Decompose(&ol,&fn,0);
    fprintf(o,"   DecomposeErr=%d, Decompose=\"%s\",\n",err,buf);
    fn.shift=2; fn.delta=5; bl=0; buf[0]=0; err=FT_Outline_Decompose(&ol,&fn,0); fn.shift=0; fn.delta=0;
    fprintf(o,"   DecomposeShiftErr=%d, DecomposeShift=\"%s\",\n",err,buf);
    ori=FT_Outline_Get_Orientation(&ol);
    fprintf(o,"   Orientation=%d,\n",(int)ori);
    { static const long ST[]={64,32,128,-64,1,3,640,-5000,0}; int s;
      fprintf(o,"   Embolden=new int[][]{\n");
      for(s=0;s<9;s++){ FT_Vector p2[32]; FT_Outline o2=ol; int e; memcpy(p2,pts,sizeof(pts)); o2.points=p2; e=FT_Outline_Embolden(&o2,ST[s]);
        fprintf(o,"    new int[]{%ld,%d",ST[s],e); for(k=0;k<c->np;k++) fprintf(o,",%ld,%ld",(long)p2[k].x,(long)p2[k].y); fprintf(o,"},\n"); }
      fprintf(o,"   },\n"); }
    { FT_Vector p2[32]; char t2[32]; FT_Outline o2=ol; FT_Matrix m={0x10000+0x2000,0x4000,-0x3000,0x18000};
      memcpy(p2,pts,sizeof(pts)); memcpy(t2,tags,sizeof(tags)); o2.points=p2; o2.tags=t2;
      FT_Outline_Translate(&o2,100,-33); fprintf(o,"   "); outline_dump("Translated",&o2); fprintf(o,",\n");
      memcpy(p2,pts,sizeof(pts)); FT_Outline_Transform(&o2,&m); fprintf(o,"   "); outline_dump("Transformed",&o2); fprintf(o,",\n");
      memcpy(p2,pts,sizeof(pts)); FT_Outline_Reverse(&o2); fprintf(o,"   "); outline_dump("Reversed",&o2);
      fprintf(o,", ReversedTags=new int[]{"); for(k=0;k<c->np;k++) fprintf(o,"%d,",(int)t2[k]); fprintf(o,"}, ReversedFlags=%d,\n",(int)o2.flags); }
    fprintf(o," },\n");
  }
  fprintf(o,"};\n");
}

int main(){
  o=fopen("FtReference.Generated.cs","w");
  fprintf(o,"// Reference values generated by compiling FreeType 2.4.3 (commit a5a32c15) ftcalc.c / fttrigon.c / ftoutln.c / ftbbox.c with MSVC x64\n// (32-bit long, FT_LONG64 path) and running them on the inputs below. Generated; do not edit.\n// Portions of this software are copyright \xC2\xA9 2010 The FreeType Project (www.freetype.org). All rights reserved.\n// Used under the FreeType License (FTL).\nnamespace PdfViewerLibrary.Engine.Tests.FreeType\n{\n internal sealed class OutlineCase\n {\n  public string Name; public int[] Points, Tags, Contours, CBox, BBox, Translated, Transformed, Reversed, ReversedTags;\n  public int BBoxErr, DecomposeErr, DecomposeShiftErr, Orientation, ReversedFlags;\n  public string Decompose, DecomposeShift; public int[][] Embolden;\n }\n internal static class FtReference\n {\n");
  calc(); trig(); outlines();
  fprintf(o," }\n}\n");
  fclose(o); return 0;
}
