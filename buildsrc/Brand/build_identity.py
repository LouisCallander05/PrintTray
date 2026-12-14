"""Build PrintTray artwork. Requires Pillow and libcairo. No external art or fonts in logo SVGs."""
from pathlib import Path
import ctypes as C, ctypes.util, re, struct, io, zipfile, sys
from PIL import Image, ImageDraw, ImageFont
B=Path(__file__).resolve().parent; A=B.parent/'Packaging/Assets'; A.mkdir(parents=True,exist_ok=True)
N='#203245'; T='#137C83'; H='#68E2E3'; P='#F5FAF8'; M='#AECAC7'; R='#28A6AC'
lib=C.CDLL(ctypes.util.find_library('cairo')); ptr=C.c_void_p; dbl=C.c_double; integer=C.c_int

def fn(name,ret,*args):
 f=getattr(lib,'cairo_'+name); f.restype=ret; f.argtypes=args; return f
surf=fn('image_surface_create',ptr,integer,integer,integer); ctx=fn('create',ptr,ptr); scale=fn('scale',None,ptr,dbl,dbl); trans=fn('translate',None,ptr,dbl,dbl); rgb=fn('set_source_rgb',None,ptr,dbl,dbl,dbl); fill=fn('fill',None,ptr); stroke=fn('stroke',None,ptr); width=fn('set_line_width',None,ptr,dbl); join=fn('set_line_join',None,ptr,integer); cap=fn('set_line_cap',None,ptr,integer); save=fn('save',None,ptr); restore=fn('restore',None,ptr); destroy=fn('destroy',None,ptr); close=fn('surface_destroy',None,ptr); png=fn('surface_write_to_png',integer,ptr,C.c_char_p)
ops={k:fn(v,None,ptr,*([dbl]*n)) for k,v,n in [('M','move_to',2),('L','line_to',2),('C','curve_to',6),('Z','close_path',0)]}
def path(d,c,w=0):return d,c,w

def mark(reverse=False):
 body=R if reverse else T
 return [path('M 15 29 L 15 6 C 15 4 16 3 18 3 L 46 3 C 48 3 49 4 49 6 L 49 29 Z',N), path('M 18 24 L 18 6 L 46 6 L 46 24 Z',P),path('M 11 18 L 53 18 L 61 26 C 62 27 62 29 62 31 L 62 48 C 62 51 60 53 57 53 L 7 53 C 4 53 2 51 2 48 L 2 31 C 2 29 2 27 3 26 Z',body),path('M 12 19 L 52 19 L 58 25 L 6 25 Z','#389FA3' if not reverse else '#58C4C6'),path('M 46 29 L 55 29 L 55 32 L 46 32 Z',H),path('M 10 39 L 22 39 L 25 42 L 39 42 L 42 39 L 54 39 L 54 53 L 10 53 Z',N),path('M 18 45 L 47 45 L 43 59 C 42.7 60.4 42 61 40 61 L 13 61 C 11.8 61 11.5 60 12 58 Z',N),path('M 20 45 L 44 45 L 40 58 L 15 58 Z',P),path('M 22 50 L 37 50 L 36.5 52 L 21 52 Z',M)]
# Each grid has its own feed width, shoulder, indicator, output mouth and paper projection.
small={16:(4,12,1,5,1,15,7,13,3,10,11,5,12,4,10,16),20:(5,15,1,6,1,19,8,16,3,12,13,6,15,4,13,20),24:(6,18,1,7,1,23,10,19,4,14,16,7,18,5,15,23)}
def micro(n,reverse=False):
 l,r,y,t,a,b,k,base,j,slot,lip,o,e,ox,ex,end=small[n]; q=[]
 def poly(c,*pts): q.append(path('M '+' L '.join(f'{x} {y}' for x,y in pts)+' Z',c))
 def rect(c,x,y,r,b):poly(c,(x,y),(r,y),(r,b),(x,b))
 rect(N,l,y,r,t+1);rect(P,l+1,y+1,r-1,t);poly(R if reverse else T,(a+2,t),(b-2,t),(b,k),(b,base-1),(b-1,base),(a+1,base),(a,base-1),(a,k));rect(H,b-4,k,b-2,k+1);poly(N,(j,slot),(o,slot),(o+1,slot+1),(e-2,slot+1),(e-1,slot),(n-j,slot),(n-j,base),(j,base));poly(N,(o,lip),(e,lip),(ex+1,end),(ox-1,end));poly(P,(o+1,lip+1),(e-1,lip+1),(ex,end-1),(ox,end-1));return q
# Original single-line word construction; these coordinates are not font glyphs.
letters=[('M 3 34 L 3 5 L 14 5 C 26 5 26 21 14 21 L 3 21',0),('M 2 34 L 2 15 M 2 22 C 4 16 8 14 13 15',28),('M 2 15 L 2 34 M 2 5 L 2 8',46),('M 2 34 L 2 15 M 2 22 C 3 12 18 11 18 23 L 18 34',56),('M 5 8 L 5 28 C 5 34 8 35 14 33 M 0 16 L 13 16',81),('M 0 5 L 24 5 M 12 5 L 12 34',100),('M 2 34 L 2 15 M 2 22 C 4 16 8 14 13 15',124),('M 17 34 L 17 15 M 17 21 C 15 12 2 12 2 25 C 2 37 15 37 17 28',142),('M 1 15 L 10 33 M 19 15 L 10 35 C 8 41 6 43 2 43',166)]
def groups(kind,rev=False,n=64):
 if kind=='mark':return [(0,0,1, micro(n,rev) if n in small else mark(rev))]
 shift=76 if kind=='lock' else 0
 g=[(0,0,1,mark(rev))] if shift else []
 for d,x in letters:g.append((shift+x+3,9 if shift else 1,1,[path(d,(P if rev else N) if x<100 else (H if rev else T),5)]))
 return g

def svg(name,w,h,g):
 out=[f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}"><title>PrintTray</title>'];
 for x,y,s,paths in g:
  out.append(f'<g transform="translate({x} {y}) scale({s})">');
  for d,c,wt in paths:
   style=f'fill="none" stroke="{c}" stroke-width="{wt}" stroke-linejoin="round"' if wt else f'fill="{c}"';out.append(f'<path {style} d="{d}"/>')
  out.append('</g>')
 (B/name).write_text('\n'.join(out+['</svg>']))
def render(w,h,g,z=1):
 s=surf(0,round(w*z),round(h*z)); c=ctx(s);scale(c,z,z)
 for x,y,sc,paths in g:
  save(c);trans(c,x,y);scale(c,sc,sc)
  for d,color,wt in paths:
   rgb(c,*[int(color[i:i+2],16)/255 for i in (1,3,5)]); tokens=iter(d.split());
   for op in tokens:ops[op](c,*[float(next(tokens)) for _ in range({'Z':0,'M':2,'L':2,'C':6}[op])]);
   if wt:width(c,wt);join(c,1);stroke(c)
   else:fill(c)
  restore(c)
 tmp=B/'.build-render.png';assert png(s,str(tmp).encode())==0;destroy(c);close(s);im=Image.open(tmp).convert('RGBA');tmp.unlink();return im
D=B/'PNG';D.mkdir(exist_ok=True)
for name,kind,w,h,rev in [('PrintTray-Mark','mark',64,64,False),('PrintTray-Mark-Reverse','mark',64,64,True),('PrintTray','lock',271,64,False),('PrintTray-Reverse','lock',271,64,True),('PrintTray-Wordmark','word',195,48,False)]:
 g=groups(kind,rev);svg(name+'.svg',w,h,g);render(w,h,g,4).save(D/(name+'.png'))
frames={};
for n in [16,20,24,32,40,48,64,96,128,256]:
 dim=n if n in small else 64;g=groups('mark',n=dim);frames[n]=render(dim,dim,g,n/dim);frames[n].save(D/f'PrintTray-{n}.png')
 if n in small:svg(f'PrintTray-Micro-{n}.svg',n,n,g)
svg('PrintTray-Micro.svg',16,16,groups('mark',n=16))
# DIB frames with alpha and transparency masks for legacy Windows, PNG at 256.
blobs=[]; entries=[];offset=6+16*len(frames)
for n,im in frames.items():
 if n==256:
  buf=io.BytesIO();im.save(buf,format='PNG');data=buf.getvalue()
 else:
  flip=im.transpose(Image.Transpose.FLIP_TOP_BOTTOM);raw=flip.tobytes('raw','BGRA');stride=((n+31)//32)*4;mask=bytearray(stride*n)
  for y in range(n):
   for x in range(n):
    if not flip.getpixel((x,y))[3]:mask[y*stride+x//8]|=128>>(x%8)
  data=struct.pack('<IiiHHIIiiII',40,n,2*n,1,32,0,len(raw),0,0,0,0)+raw+mask
 entries.append(struct.pack('<BBBBHHII',n%256,n%256,0,0,1,32,len(data),offset));blobs.append(data);offset+=len(data)
(B/'PrintTray.ico').write_bytes(struct.pack('<HHH',0,1,len(frames))+b''.join(entries+blobs))
for nm,n in [('Square44',44),('Square150',150),('StoreLogo',50)]:render(64,64,groups('mark'),n/64).save(A/(nm+'.png'))
# Board and 1:1 proof are raster specimens; emblems and wordmarks remain vector masters.
fontdir=Path('/usr/share/fonts/truetype/dejavu');
def text(im,pos,txt,size,color=N,font='DejaVuSansMono'):
 ImageDraw.Draw(im).text(pos,txt,font=ImageFont.truetype(str(fontdir/(font+'.ttf')),size),fill=color,anchor='lt')
def paste(im,art,x,y):im.paste(art,(x,y),art)
def proof():
 im=Image.new('RGB',(352,112),'white');d=ImageDraw.Draw(im);d.rectangle((0,56,352,112),fill=N)
 for row in range(2):
  y=row*56;fg=P if row else N;text(im,(14,y+22),'1:1',11,fg)
  for i,n in enumerate(small):
   x=60+i*96;paste(im,frames[n],x,y+(56-n)//2);text(im,(x+n+5,y+23),str(n),10,fg)
 return im
proof().save(B/'Notification-Proof.png');board=Image.new('RGB',(1344,930),P);draw=ImageDraw.Draw(board);draw.rectangle((0,0,1344,60),fill=N);text(board,(48,24),'PRINTTRAY  /  VISUAL IDENTITY',16,P);text(board,(1100,24),'ASSET PLATE  01',16,P);paste(board,render(271,64,groups('lock'),2.7),48,100);text(board,(52,312),'01   PRIMARY SIGNATURE',16);draw.line((48,362,1296,362),fill=M,width=2);draw.rectangle((0,397,669,708),fill=N);paste(board,render(64,64,groups('mark',True),2.95),56,447);text(board,(296,485),'Reverse mark',30,P,'DejaVuSans');text(board,(298,540),'Bright housing on navy.',15,P);text(board,(726,430),'02   NATIVE TRAY ICONS',16);board.paste(proof(),(729,521));text(board,(730,656),'Actual pixels  /  light + dark',15);text(board,(52,754),'03   MATERIAL PALETTE',16)
for i,(name,col) in enumerate([('Housing',T),('Ink',N),('Signal',H),('Paper',P)]):
 x=52+322*i;draw.rectangle((x,803,x+45,848),fill=col,outline=M if col==P else col);text(board,(x+60,804),name,20,N,'DejaVuSans');text(board,(x+60,835),col,14)
draw.line((48,886,1296,886),fill=M,width=2);text(board,(52,900),'FEED SHEET  /  RECESSED TRAY  /  OUTPUT SHEET',13);board.save(B/'BrandBoard.png')
if len(sys.argv)>1:
 import shutil
 out=Path(sys.argv[1]);out.mkdir(parents=True,exist_ok=True)
 for a,b in [('BrandBoard.png','PrintTray-Brand-Preview.png'),('Notification-Proof.png','PrintTray-Actual-Size.png')]:shutil.copyfile(B/a,out/b)
 with zipfile.ZipFile(out/'PrintTray-Brand-Kit.zip','w',zipfile.ZIP_DEFLATED) as zz:
  for f in sorted([*B.glob('*.svg'),*B.glob('*.md'),*B.glob('*.ico'),*B.glob('*.png'),*D.glob('*.png'),Path(__file__).resolve()]):zz.write(f,'Brand/'+str(f.relative_to(B)))
  for f in sorted(A.glob('*.png')):zz.write(f,'Packaging/Assets/'+f.name)
