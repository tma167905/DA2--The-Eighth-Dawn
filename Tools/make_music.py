"""Soạn hai bản nhạc nền êm (tự tổng hợp, không dùng mẫu của ai). Vòng lặp kín: đuôi âm quay về đầu bản."""
import numpy as np, sys
from scipy.io import wavfile
from scipy.signal import butter, sosfilt
SR=44100
N={'C':0,'D':2,'E':4,'F':5,'G':7,'A':9,'B':11}
def hz(n):
    s=n[0]; acc=n.count('#'); o=int(n[-1]); return 440*2**((N[s]+acc+12*(o+1)-69)/12)
class Mix:
    def __init__(s,bars,bpm): s.beat=60/bpm; s.n=int(round(bars*4*s.beat*SR)); s.dry=np.zeros((2,s.n)); s.wet=np.zeros((2,s.n))
    def add(s,sig,at,pan,vol,send):
        i=int(at*s.beat*SR); idx=(i+np.arange(len(sig)))%s.n
        L,R=np.cos((pan+1)*np.pi/4),np.sin((pan+1)*np.pi/4)
        for c,g in ((0,L),(1,R)):
            np.add.at(s.dry[c],idx,sig*vol*g); np.add.at(s.wet[c],idx,sig*vol*g*send)
def felt(f,sec,vel=1.):   # piano nỉ: ít họa âm, gõ mềm
    t=np.arange(int(SR*(sec+2.2)))/SR; y=np.zeros_like(t)
    for k,a in enumerate((1,.42,.16,.07,.03),1):
        fk=f*k*np.sqrt(1+.0002*k*k)
        if fk<9000: y+=a*vel**(k*.35)*np.sin(2*np.pi*fk*t+k)*np.exp(-t*(.75+.55*k)*(f/300)**.35)
    rel=np.clip(1-(t-sec)/2.1,0,1)**2; return y*(1-np.exp(-t/.007))*np.where(t<sec,1,rel)*vel
def box(f,vel=1.):        # hộp nhạc / kalimba
    t=np.arange(int(SR*2.6))/SR
    y=np.sin(2*np.pi*f*t)*np.exp(-t*2.1)+.18*np.sin(2*np.pi*f*2.0*t)*np.exp(-t*4)+.05*np.sin(2*np.pi*f*5.4*t)*np.exp(-t*14)
    return y*(1-np.exp(-t/.004))*np.clip((2.6-t)/.3,0,1)*vel
def pad(f,sec,rng):       # đệm dây ấm, vào ra rất chậm
    a,r=1.6,2.4; t=np.arange(int(SR*(sec+r)))/SR; y=np.zeros_like(t)
    for d in (-.0022,0,.0019):
        p=rng.uniform(0,6.28)
        for k,g in ((1,1),(2,.28),(3,.09)): y+=g*np.sin(2*np.pi*f*(1+d)*k*t+p*k)
    env=np.minimum(np.sin(np.clip(t/a,0,1)*np.pi/2)**2,np.cos(np.clip((t-sec)/r,0,1)*np.pi/2)**2)
    return y/3*env
def reverb(x,sec,rng):
    m=int(SR*sec); t=np.arange(m)/SR; n=x.shape[1]; out=np.zeros_like(x)
    for c in range(2):
        ir=rng.standard_normal(m)*np.exp(-t*6.2/sec)*(1-np.exp(-t/.02)); ir=sosfilt(butter(2,[180,3200],'band',fs=SR,output='sos'),ir); ir/=np.sqrt((ir**2).sum())
        out[c]=np.fft.irfft(np.fft.rfft(x[c])*np.fft.rfft(ir,n),n)
    return out
def finish(m,path,rng,rms):
    y=m.dry+.55*reverb(m.wet,2.8,rng)
    F=np.fft.rfftfreq(m.n,1/SR); g=1/np.sqrt(1+(F/5200)**4)*(F**2/(F**2+35**2)); y=np.fft.irfft(np.fft.rfft(y,axis=1)*g,m.n,axis=1)
    y*=rms/np.sqrt((y**2).mean()); y=np.tanh(y*1.05)/1.05
    wavfile.write(path,SR,(np.clip(y,-1,1).T*32767).astype(np.int16)); print(path,round(m.n/SR,1),'s peak',round(abs(y).max(),2))
def play(m,line,at,fn,pan,vol,send):
    for tok in line.split():
        n,d=tok.split(':'); d=float(d)
        if n!='-': fn(m,n,at,d,pan,vol,send)
        at+=d
def f_felt(m,n,at,d,pan,vol,send): m.add(felt(hz(n),d*m.beat*1.1),at,pan,vol,send)
def f_box(m,n,at,d,pan,vol,send): m.add(box(hz(n)),at,pan,vol,send)

def base(path):   # căn cứ + menu: 63 nhịp/phút, Đô trưởng
    rng=np.random.default_rng(8); m=Mix(32,63)
    CH={'C':('C3','G3 D4 E4'),'Em':('E3','G3 B3 D4'),'F':('F2','A3 C4 E4'),'G':('G2','G3 B3 D4'),'Am':('A2','G3 C4 E4'),'Dm':('D3','F3 A3 C4'),'Gs':('G2','G3 C4 D4')}
    A='C Em F G Am Em F Gs'.split(); A2='C Em F G Am F Gs C'.split(); B='F G Em Am F G C C'.split()
    for i,c in enumerate(A+A2+B+A2):
        b,up=CH[c]; at=i*4
        m.add(felt(hz(b),3.6*m.beat,.8),at,-.1,.34,.3)
        for j,n in enumerate(up.split()):
            m.add(pad(hz(n),4*m.beat-.3,rng),at,(-.5,.0,.5)[j],.11,.6)
            m.add(felt(hz(n),1.5*m.beat,.6),at+1+j*(.5 if i%2 else 1),(-.3,.05,.3)[j],.15,.45)
    a1='E5:2 D5:1 G4:1 B4:3 -:1 C5:1.5 D5:.5 E5:2 D5:3 -:1 '
    a1b='E5:2 C5:1 A4:1 G4:3 -:1 A4:1 C5:1 E5:2 D5:4 '
    a2b='C5:1.5 B4:.5 A4:2 A4:1 C5:1 E5:1 G5:1 G5:2 D5:2 C5:4 '
    b='A5:2 G5:1 E5:1 D5:3 -:1 G5:1.5 E5:.5 D5:2 C5:3 -:1 A4:1 C5:1 E5:2 D5:2 B4:2 C5:4 -:4 '
    play(m,a1+a1b,0,f_felt,.12,.40,.5); play(m,a1+a2b,32,f_felt,.12,.40,.5); play(m,b,64,f_box,.2,.24,.8); play(m,a1+a2b,96,f_felt,.12,.38,.5)
    for at,n in ((14,'G5'),(15,'B5'),(30,'D5'),(31,'G5'),(46,'G5'),(47,'D6'),(62,'E5'),(63,'G5'),(92,'E5'),(93,'G5'),(94,'C6'),(110,'B5'),(126,'G5')): m.add(box(hz(n)),at,.45,.10,1.)
    finish(m,path,rng,.11)

def village(path):   # khu định cư: 76 nhịp/phút, Sol trưởng, rải đàn nhẹ
    rng=np.random.default_rng(21); m=Mix(32,76)
    CH={'G':('G2','D3 G3 B3 D4'),'C':('C3','E3 G3 B3 D4'),'D':('D3','F#3 A3 D4 E4'),'Em':('E3','G3 B3 D4 F#4'),'Am':('A2','E3 G3 C4 E4'),'Bm':('B2','F#3 A3 D4 F#4')}
    A='G C G D Em C Am D'.split(); A2='G C G D Em C D G'.split(); B='C D Bm Em C G Am D'.split()
    for i,c in enumerate(A+A2+B+A2):
        b,up=CH[c]; up=up.split(); at=i*4
        m.add(felt(hz(b),3.4*m.beat,.75),at,-.1,.30,.3)
        for n in up[1:]: m.add(pad(hz(n),4*m.beat-.3,rng),at,rng.uniform(-.5,.5),.075,.6)
        for j,k in enumerate((0,1,2,3,2,1)): m.add(box(hz(up[k]),.8),at+.5+j*.5,(-.4,-.15,.15,.4)[k],.15 if j else .18,.35)
    a1='B4:1 D5:1 G5:2 E5:1.5 D5:.5 B4:2 D5:3 B4:1 A4:4 '
    a1b='G4:1 B4:1 D5:2 E5:1 D5:1 C5:2 C5:1 B4:1 A4:1 C5:1 A4:4 '
    a2b='G4:1 B4:1 E5:2 D5:1 C5:1 E5:2 D5:1.5 B4:.5 A4:2 G4:4 '
    b='E5:1.5 G5:.5 E5:2 F#5:1 E5:1 D5:2 D5:2 B4:2 G4:3 -:1 E5:1 D5:1 C5:2 B4:1 D5:1 G5:2 E5:1 C5:1 B4:1 C5:1 A4:4 '
    play(m,a1+a1b,0,f_felt,.1,.36,.5); play(m,a1+a2b,32,f_felt,.1,.36,.5); play(m,b,64,f_box,.15,.26,.8); play(m,a1+a2b,96,f_felt,.1,.36,.5)
    finish(m,path,rng,.11)
d=sys.argv[1]
(base if sys.argv[2]=='base' else village)(d+('/music_base_calm.wav' if sys.argv[2]=='base' else '/music_a01_calm.wav'))
