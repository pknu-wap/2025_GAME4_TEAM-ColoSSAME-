# 성급 효과 그림 생성: fx{3,4,5}_{0..7}.png (62x56, 8프레임 반복)
import zlib,struct,math,random,os
D=os.path.dirname(os.path.abspath(__file__))
def save(n,w,h,g):
    raw=b''.join(b'\0'+b''.join(bytes(c) for c in q) for q in g);k=lambda t,d:struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d))
    open(os.path.join(D,n),'wb').write(b'\x89PNG\r\n\x1a\n'+k(b'IHDR',struct.pack('>IIBBBBB',w,h,8,6,0,0,0))+k(b'IDAT',zlib.compress(raw))+k(b'IEND',b''))
W,H,F=62,56,8
random.seed(11); L=[[random.random() for _ in range(24)] for _ in range(4)]
def vn(x,y):
    xi,yi=math.floor(x),math.floor(y); s=lambda t:t*t*(3-2*t); fx,fy=s(x-xi),s(y-yi); g=lambda i,j:L[j%4][i%24]
    return (g(xi,yi)*(1-fx)+g(xi+1,yi)*fx)*(1-fy)+(g(xi,yi+1)*(1-fx)+g(xi+1,yi+1)*fx)*fy
def frame(t,f):
    g=[[(0,0,0,0)]*W for _ in range(H)]; p=math.sin(2*math.pi*f/F)
    for y in range(H):
        for x in range(W):
            dx,dy=x-30.5,y-34; c=None
            if t==5:
                n=vn(x/4.2,(y+f*4)/8)-.5
                r=math.hypot(dx/26,dy/(29 if dy<0 else 17)); edge=1-r+n*(.34+max(0,-dy)*.016)
                c=(0xff,0xdf,0x86,240) if edge>.34 else (0xff,0xae,0x3e,235) if edge>.2 else (0xf0,0x76,0x26,225) if edge>.08 else (0xc2,0x40,0x1e,200) if edge>0 else None
            elif t==4:
                n=vn(x/6,(y+f*4)/8)-.5; r=math.hypot(dx/27,dy/(28 if dy<0 else 19)); edge=1-r+n*.16+p*.035
                c=(0xc9,0xa6,0xff,120) if edge>.2 else (0xa0,0x72,0xea,165) if edge>.09 else (0x74,0x46,0xc4,205) if edge>0 else None
            else:
                r=math.hypot(dx/(28.5+p),(y-46)/(7.6+p*.4))
                c=(0xa8,0xe0,0xff,255) if .84<r<=1 else (0x4a,0x90,0xd6,150) if r<=.84 else None
            if c:g[y][x]=c
    for i in range({3:4,4:6,5:7}[t]):
        random.seed(i*31+t); bx=random.choice([random.randint(2,10),random.randint(51,59)]); q=(f+random.randint(0,7))%8; y=int(47-q*5.4)
        c={3:(0xc8,0xec,0xff),4:(0xec,0xdc,0xff),5:(0xff,0xf4,0xc0)}[t]
        for k in range(2):
            if 0<=y+k<H: g[y+k][bx]=c+(255-q*22,)
    return g
for t in(3,4,5):
    for f in range(F): save(f'fx{t}_{f}.png',W,H,frame(t,f))
