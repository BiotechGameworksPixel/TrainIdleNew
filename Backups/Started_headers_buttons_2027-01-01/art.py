from PIL import Image
D='Assets/_Project/Art/UINew/Extras/'
def h(s): return tuple(int(s[i:i+2],16) for i in(0,2,4))+(255,)
W=21;H=13
def paint(inside,line,low,face,edge,top=None,hover=False,flat=False,sheen=None,shift=0):
    """inside(x,y): is the pixel in the shape (coordinates in the 21x13 picture)."""
    im=Image.new('RGBA',(W,H),(0,0,0,0)); I=lambda x,y:0<=x<W and 0<=y<H and inside(x,y)
    n4=((1,0),(-1,0),(0,1),(0,-1))
    for y in range(H):
        for x in range(W):
            if I(x,y):
                rim=any(not I(x+a,y+b) for a,b in n4)
                if rim: c=low if (not I(x,y+1) or y>=9) and not flat else line
                elif not flat and not I(x,y+2): c=edge
                elif top and not I(x,y-2): c=top
                else: c=face
                im.putpixel((x,y),h(c))
            elif hover and any(I(x+a,y+b) for a,b in n4): im.putpixel((x,y),(255,255,255,255))
    return im
def rows(ins,y0,y1,x0=1,x1=19):
    """ins: pixels taken off left and right, per row from the top; (left,right) or one number."""
    def f(x,y):
        if y<y0 or y>y1: return False
        k=y-y0; l,r=ins(k,y1-y)
        return x0+l<=x<=x1-r
    return f
def cut(n,top=True,bottom=True):
    def g(k,m):
        v=max(n-k if top else 0,n-m if bottom else 0,0); return v,v
    return g
def pill(k,m):
    t=[4,2,1,1]; d=min(k,m); v=t[d] if d<4 else 0; return v,v
def sign(k,m):
    d=min(k,m); c={0:1}.get(d,0); return c,max(0,5-d)
def tab(k,m):
    v={0:2,1:1}.get(k,0); return v,v
def three(name,shape,cols,pressed_cols):
    line,low,face,edge=cols
    paint(rows(shape,1,11),line,low,face,edge).save(D+name+'_Normal.png')
    paint(rows(shape,1,11),line,low,face,edge,hover=True).save(D+name+'_Hover.png')
    line,low,face,edge=pressed_cols
    paint(rows(shape,2,11),line,low,face,edge).save(D+name+'_Pressed.png')
three('ButtonSign',sign,('33407d','282f49','607cb8','405177'),('282f49','282f49','405177','405177'))
three('ButtonChoice',pill,('604b54','47313d','928088','6b5564'),('20433b','20433b','4d8f63','4d8f63'))
# tabs: round on top, straight below; the open one is light, a row higher and has an orange edge on top
paint(rows(tab,2,12),'47313d','47313d','7d6a73','7d6a73',flat=True,top='928088').save(D+'ButtonTab_Normal.png')
paint(rows(tab,2,12),'47313d','47313d','928088','928088',flat=True,top='a89aa0',hover=True).save(D+'ButtonTab_Hover.png')
im=paint(rows(tab,0,12),'6c342f','6c342f','e3d5c6','e3d5c6',flat=True,top='d07830')
for x in range(W):
    if im.getpixel((x,12))[3] and 1<x<19: im.putpixel((x,12),h('e3d5c6'))
im.save(D+'ButtonTab_Pressed.png')
# red: corners cut off, like a stop sign
sheet=Image.new('RGBA',(63,13),(0,0,0,0)); c=('6d1d1e','541112','9e4539','7a3045')
sheet.paste(paint(rows(cut(3),1,11),*c),(0,0)); sheet.paste(paint(rows(cut(3),1,11),*c,hover=True),(21,0))
sheet.paste(paint(rows(cut(3),2,11),'541112','541112','7a3045','7a3045'),(42,0)); sheet.save(D+'ButtonsRed.png')
S=8;o=Image.new('RGB',(63*S,52*S+30),(196,168,152))
for r,n in enumerate(['ButtonSign','ButtonChoice','ButtonTab']):
    for k,s in enumerate(['Normal','Hover','Pressed']):
        i=Image.open(D+n+'_'+s+'.png').resize((W*S,H*S),0); o.paste(i,(k*W*S,r*(H*S+10)),i)
i=sheet.resize((63*S,H*S),0); o.paste(i,(0,3*(H*S+10)),i); o.save('Temp/Boards/newbuttons.png')
