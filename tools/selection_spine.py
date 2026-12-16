"""Build Spine attachments directly against the original selection texture, without duplicating the page."""
from pathlib import Path
import math,json,struct
from math import sin,cos,pi
base=Path(__file__).resolve().parents[1]/'StS2Mod/images/char_select'
def poly(s):
 return [tuple(map(float,p.split(','))) for p in s.split()]
def cross(a,b,c):return (b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
def tris(p):
 ids=list(range(len(p)))
 if sum(cross((0,0),a,b) for a,b in zip(p,p[1:]+p[:1]))<0:ids.reverse()
 while len(ids)>2:
  for j,b in enumerate(ids):
   a,c=ids[j-1],ids[(j+1)%len(ids)]
   if cross(p[a],p[b],p[c])<1e-6:continue
   if any(min(cross(p[t],p[u],p[i]) for t,u in ((a,b),(b,c),(c,a)))>=-1e-6 for i in ids if i not in (a,b,c)):continue
   yield a,b,c
   ids.pop(j)
   break
  else:
   if len(ids)>3:raise ValueError(ids)
   break
def build(actor):
 folder=base/actor
 w,h=struct.unpack('>II',(folder/'background.png').read_bytes()[16:24])
 sx,sy=w/1000,h/562
 ox=oy=0
 bones=[dict(name='root')]
 piv={'root':(0,0)}
 slots=[];skin={};anim={'bones':{},'slots':{}}
 def joint(name,parent,x,y,angle=0,dy=0,phase=0,cycles=1,dx=0):
  x,y=x*sx+ox,y*sy+oy
  a,b=piv[parent]
  bones.append(dict(name=name,parent=parent,x=round(x-a,3),y=round(b-y,3)))
  piv[name]=(x,y)
  keys=anim['bones'][name]={}
  def wave(i):
   t=2*pi*i*cycles/48+phase
   return sin(t)-.09*sin(2*t)
  if angle:keys['rotate']=[dict(time=i/8,value=round(angle*wave(i),4)) for i in range(49)]
  if dx or dy:keys['translate']=[dict(time=i/8,x=round(dx*wave(i),4),y=round(dy*wave(i),4)) for i in range(49)]
 def part(name,bone,outline,uv=None,chain=None):
  p=poly(outline) if isinstance(outline,str) else outline
  ids=list(tris(p))
  if chain:
   # Split triangles at bone intervals so cloth follows the full chain.
   def split(a,b,c,depth=0):
    if depth==(4 if name=="silk" else 3 if name=="hood_cloth" else 2):
     yield a,b,c
     return
    m,n,q=[((r[0]+s[0])/2,(r[1]+s[1])/2) for r,s in ((a,b),(b,c),(c,a))]
    for tri in ((a,m,q),(m,b,n),(q,n,c),(m,n,q)):yield from split(*tri,depth+1)
   triangles=[t for i,j,k in ids for t in split(p[i],p[j],p[k])]
   p=list(dict.fromkeys(v for t in triangles for v in t))
   lookup={v:i for i,v in enumerate(p)}
   ids=[[lookup[v] for v in t] for t in triangles]
  v=[];tex=[]
  for x,y in p:
   u,z=uv(x,y) if uv else (x,y)
   tex.extend([round((u*sx+ox)/w,7),round((z*sy+oy)/h,7)])
   links=[(bone,1)] if not chain else chain(x,y)
   if chain:v.append(len(links))
   for link,wt in links:
    a,b=piv[link]
    if chain:v.append(list(piv).index(link))
    v.extend([round(x*sx+ox-a,3),round(b-y*sy-oy,3)])
    if chain:v.append(round(wt,6))
  slots.append(dict(name=name,bone=bone,attachment=name))
  skin[name]={name:dict(type='mesh',path='art',uvs=tex,triangles=[i for t in ids for i in reversed(t)],vertices=v,width=w,height=h)}
 def backing(name,parent,outline,u,z,scale=.09):
  p=poly(outline)
  cx=sum(a for a,b in p)/len(p);cy=sum(b for a,b in p)/len(p)
  part(name,parent,p,lambda x,y:(u+(x-cx)*scale,z+(y-cy)*scale))
 def light(name,parent,x,y,size,color,alpha,phase,cycles=2):
  a,b=piv[parent]
  slots.append(dict(name=name,bone=parent,attachment='gleam',blend='additive'))
  skin[name]={'gleam':dict(x=round(x*sx+ox-a,2),y=round(b-y*sy-oy,2),width=size,height=size)}
  anim['slots'][name]={'rgba':[dict(time=i/8,color=color+('%02x'%round(alpha*(.60+.40*cos(phase+i*pi*cycles/24))))) for i in range(49)]}
 part('scene','root','0,0 1000,0 1000,562 0,562')
 if actor=='paladin':
  sx=sy=1;ox,oy=560,280
  joint('forearm','root',233,504,.32,6,0,1,1)
  joint('wrist','forearm',315,377,.72,1,-.5)
  joint('thumb','wrist',247,247,1.22,0,-.65)
  joint('index','wrist',244,287,1.35,0,-.9)
  joint('index_tip','index',302,215,.8,0,-1.16)
  joint('middle','wrist',282,326,-.8,0,-1.1)
  joint('middle_tip','middle',363,276,-.95,0,-1.38)
  joint('ring','wrist',321,354,-.65,0,-1.37)
  # Shoulder plate behind the gauntlet, dark leather under the overlapping fingers.
  backing('sleeve','root','150,445 154,383 204,310 202,219 270,167 402,230 439,277 438,325 414,361 410,398 386,489 311,540 225,550 172,503',144,460,.09)
  backing('sky','root','174,103 211,78 237,85 269,129 264,165 181,188',128,104,.54)
  # Continue the visible facets of the pauldron behind the articulated hand.
  part('pauldron','root','168,169 200,157 268,135 327,135 351,144 389,163 435,200 449,222 448,260 389,299 209,259 190,202',lambda x,y:(387+(x-330)*.14,176+(y-184)*.18))
  backing('rim','root','166,170 204,155 266,134 301,131 232,158 175,172 147,187',157,185,.04)
  backing('seam','root','167,183 199,158 258,152 224,216 158,207',178,192,.08)
  backing('plateLight','root','149,201 202,160 261,141 310,134 253,174 207,196',178,190,.12)
  backing('plateMid','root','212,212 314,133 347,144 308,199 250,226',294,151,.04)
  backing('plateDark','root','227,245 350,143 397,170 435,204 449,230 438,246 373,269 328,233',403,186,.13)
  backing('trim','root','143,207 193,210 273,236 284,252 190,241',159,222,.23)
  backing('under','root','193,244 218,239 240,256 221,308 209,304 203,276',153,261,.25)
  part('bracer','forearm','218,308 259,280 411,338 410,383 384,486 355,511 311,536 262,545 228,547 197,526 163,490 151,453 153,415 159,385')
  backing('leather','forearm','221,302 260,239 383,278 407,359 381,390 342,405 282,397 242,375',317,403,.04)
  part('palm','wrist','216,269 240,232 301,220 322,235 349,236 418,272 433,285 434,320 406,361 373,393 347,403 302,399 256,382 232,350 218,307')
  backing('liner','wrist','217,263 235,210 302,214 329,235 351,238 403,264 423,288 391,322 316,359 267,338 222,304 224,300',332,347,.053)
  part('thumb_plate','thumb','214,271 206,209 186,177 189,137 181,114 181,107 213,85 228,91 258,129 264,166 275,187 249,228')
  part('ring_plate','ring','297,342 337,315 421,260 425,278 404,315 355,353 320,370')
  def hinged(a,b,center):
   def weights(x,y):
    t=max(0,min(1,(x-center+13)/26))
    return [(a,1-t),(b,t)]
   return weights
  part('index_plate','index','220,287 223,263 234,239 262,206 295,178 347,146 366,156 374,175 350,210 325,233 285,281 253,302',chain=hinged('index','index_tip',300))
  part('middle_plate','middle','268,333 268,310 278,292 301,278 352,255 400,218 420,205 436,212 443,232 421,262 394,292 348,323 310,345 288,347',chain=hinged('middle','middle_tip',362))
  light('reflection','root',502,276,125,'ffcc77',46,.15)
  sx,sy=w/1000,h/562;ox=oy=0
  light('crest','root',650,356,170,'ffc66b',67,.2)
  light('helm','root',582,136,80,'ffdb98',74,1.5)
 if actor=='bard':
  # Chain at the shoulder, then progressively looser folds toward the free hem.
  joint('clasp','root',599,242,.20,0,0,2)
  joint('fold','clasp',491,304,.43,0,-.72,2)
  joint('drape','fold',376,358,.62,0,-1.5,2)
  joint('hem','drape',244,407,.85,0,-2.25,2)
  joint('tip','hem',122,396,1.0,0,-3.1,2)
  joint('feather','root',664,165,1.45,0,-.8,2)
  def cloth(x,y):
   joints=[(600,'root'),(552,'clasp'),(450,'fold'),(318,'drape'),(181,'hem'),(64,'tip')]
   for (x0,a),(x1,b) in zip(joints,joints[1:]):
    if x>=x1:
     t=max(0,min(1,(x0-x)/(x0-x1)))
     return [(a,1-t),(b,t)]
   return [('tip',1)]
  edge='0,390 47,375 123,339 139,340 241,403 333,351 393,345 488,305 550,256 590,215 557,282 544,325 463,377 394,468 356,471 247,451 222,472 175,480 142,417 79,382 43,377'
  backing('cloud','root','0,388 124,337 144,339 241,401 333,348 393,344 488,302 549,253 589,212 577,242 518,325 392,429 169,480 140,415 79,380 43,375 0,392',207,342,.19)
  backing('lower_fold','root','302,413 417,364 546,321 395,470 352,472 300,462',417,466,.12)
  backing('distant_cloud','root','125,396 232,414 307,425 311,464 249,453 221,473 174,481 142,419',247,472,.15)
  part('silk','clasp',edge,chain=cloth)
  plume='665,168 638,130 626,110 611,82 628,91 602,61 588,25 609,34 630,55 647,79 660,112'
  backing('haze','root','660,136 609,83 618,81 584,21 612,31 650,76 662,109',563,69,.3)
  part('quill','feather',plume)
  light('sun','root',266,127,308,'ffda8e',36,.2,1)
 if actor=='thief':
  joint('coin','root',253,178,-6,17,.15,2,2)
  joint('index','root',216,372,1.85,0,-.5,2)
  joint('tip','index',223,325,.9,0,-.8,2)
  backing('shadow','root','218,208 229,172 256,138 277,128 296,134 289,185 259,231 225,224',349,157,.8)
  part('sovereign','coin','222,212 223,197 231,175 245,153 259,139 271,135 280,137 288,147 284,169 272,196 258,214 242,224 230,220')
  backing('shade','root','198,354 216,305 227,272 247,280 251,306 233,369',172,282,.22)
  part('finger','index','201,354 212,320 233,313 241,329 233,369 219,375 203,371')
  part('fingertip','tip','210,329 224,295 230,276 238,277 246,283 247,307 240,333 221,347')
  light('gold','coin',240,189,90,'ffbf57',78,.5,4)
  light('spark','coin',263,147,32,'fff4c2',177,1,4)
 if actor=='scholar':
  joint('wrist','root',380,416,1.35,1,0)
  joint('thumb','wrist',328,375,-1.7,0,-.47)
  joint('leaf','root',927,336,2.9,0,-.6,2)
  joint('leaf_tip','leaf',942,278,2,0,-1.2,2)
  backing('shadow','root','289,335 292,308 299,307 319,346 343,374 299,378',268,311,.10)
  backing('hair','root','211,392 219,384 245,380 258,386 312,365 381,411 349,443 269,431 249,406 212,396',202,414,.13)
  backing('lining','root','300,403 349,387 377,394 388,423 374,439 299,441',387,446,.11)
  part('hand','wrist','213,394 219,386 242,382 257,388 300,370 321,353 353,389 375,403 383,421 376,438 321,441 273,431 250,405 224,400')
  part('thumb_pad','thumb','290,329 292,314 297,309 302,314 312,340 319,352 333,364 342,381 305,386 303,362 295,347')
  backing('sky','root','914,317 927,272 942,245 966,229 956,269 932,334',914,220,.4)
  part('page','leaf','917,316 928,277 941,254 963,233 956,253 940,277 929,337',chain=lambda x,y:[('leaf',max(0,min(1,(y-260)/40))),('leaf_tip',1-max(0,min(1,(y-260)/40)))])
  light('orb','root',321,143,230,'9f8aff',100,1)
  light('magic','wrist',299,351,152,'c0acff',58,0)
 if actor=='plague_doctor':

  joint('flask','root',820,425,2.3,1,-.6)
  joint('cloak','root',566,372,.95,0,0,2)
  joint('fringe','cloak',478,397,1.55,0,-1.2,2)
  # Leave the beak and lenses on the static page. Only the hood wraps around the opening.
  sx=sy=1;ox,oy=1080,0
  joint('hood','root',221,327,.42,3.3,0)
  joint('left_fold','hood',146,286,.72,1.4,-1.15,1,-1.6)
  joint('right_fold','hood',331,294,-.54,1.0,-.64,1,1.4)
  for key in anim['bones']['hood']['translate']:key['y']+=3.5
  def hood_weights(x,y):
   anchor=max(0,min(1,(y-184)/112))
   left=max(0,min(1,(213-x)/92))
   right=max(0,min(1,(x-256)/90))
   return [('root',anchor),('hood',(1-anchor)*(1-left-right)),('left_fold',(1-anchor)*left),('right_fold',(1-anchor)*right)]
  backing('inner_shadow','root','112,286 164,201 206,157 249,121 274,124 308,174 339,240 337,261 310,221 302,184 289,164 259,144 231,150 205,168 180,209 166,263',157,264,.06)
  cloth_edge='62,267 97,222 133,148 129,134 119,126 142,102 181,68 225,40 264,64 291,94 322,152 348,227 372,277 353,299 303,333 340,280 320,225 303,181 283,147 261,132 238,141 210,164 174,205 118,284 133,308 211,344 100,308 70,284'
  part('hood_cloth','hood',cloth_edge,chain=hood_weights)
  sx,sy=w/1000,h/562;ox=oy=0
  backing('robe','root','810,423 824,412 853,465 878,468 894,486 895,513 879,535 858,540 843,532 833,513 835,480',800,501,.19)
  part('bottle','flask','812,423 824,415 831,425 828,430 851,467 863,466 877,470 889,484 893,508 887,525 875,535 857,537 844,531 836,518 834,500 838,482 819,437')
  backing('mist','root','386,424 424,399 449,395 495,401 550,387 509,427 445,418',430,363,.42)
  part('rag','cloak','388,424 423,404 447,398 498,403 545,393 527,417 497,433 460,417 417,416',chain=lambda x,y:[('cloak',max(0,min(1,(x-444)/62))),('fringe',1-max(0,min(1,(x-444)/62)))])
  # The painting is flattened. Keep the lights inside the open sky on both sides of the silhouette.
  # Each cycle resets during a fully transparent interval, including across the loop boundary.
  trails=[(95,451,114),(151,370,137),(196,495,112),(228,290,120),
          (267,429,145),(313,506,128),(331,349,122),(378,398,167),
          (401,268,108),(431,389,129),(466,311,152),(493,371,116),
          (516,227,119),(556,180,98),(599,131,94),(826,153,95),
          (857,215,138),(884,311,137),(902,187,115),(941,363,150)]
  for i,(x,y,rise) in enumerate(trails):
   name=f'wisp{i}'
   bones.append(dict(name=name,parent='root',x=round(x*sx,2),y=round(-y*sy,2)))
   track=anim['bones'][name]={'translate':[],'scale':[]}
   size=[.63,1.15,.8,.52,1.0][i%5]
   layers=[('mist',56,78,-4,'16dfd2',52),('tail',10,33,-5,'2cfff0',96),('core',7,10,1,'adfff9',176)]
   for label,width,height,offset,tint,opacity in layers:
    slot=name+label
    slots.append(dict(name=slot,bone=name,attachment='gleam',blend='additive'))
    skin[slot]={'gleam':dict(y=offset*size,width=round(width*size),height=round(height*size))}
    anim['slots'][slot]={'rgba':[]}
   for k in range(49):
    t=((k+17*i+3)%48)/48
    fade=sin(pi*min(1,max(0,(t-.07)/.84)))**1.6
    drift=sin(t*pi*2+i*2.3)*(5+i%4)+(-1)**i*13*t
    track['translate'].append(dict(time=k/8,x=round(drift,3),y=round(rise*sy*(t*.78+.22*t*t),3)))
    track['scale'].append(dict(time=k/8,x=round(.7+.7*t,3),y=round(.65+.48*fade,3)))
    for label,width,height,offset,tint,opacity in layers:
     strength=fade*(.9+.1*sin(t*5*pi+i))*(1 if label=='mist' else (1-.42*t))
     anim['slots'][name+label]['rgba'].append(dict(time=k/8,color=tint+('%02x'%round(opacity*strength))))
 obj=dict(skeleton=dict(spine='4.2.43',x=0,y=-h,width=w,height=h),bones=bones,slots=slots,skins=[dict(name='default',attachments=skin)],animations=dict(animation=anim))
 (folder/'background.spine-json').write_text(json.dumps(obj,separators=(',',':')))
 atlas=f'background.png\nsize:{w},{h}\nfilter:Linear,Linear\nart\nbounds:0,0,{w},{h}\n'
 if any('blend' in s for s in slots):atlas+='\n../gleam.png\nsize:24,24\nfilter:Linear,Linear\ngleam\nbounds:0,0,24,24\n'
 (folder/'background.atlas').write_text(atlas)
for actor in ('paladin','scholar','thief','bard','plague_doctor'):build(actor)
