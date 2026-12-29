import numpy as np, wave, os
SR=44100
A="Assets/_Project/Audio/"
def lp(x,fc):
    a=np.exp(-2*np.pi*fc/SR); y=np.zeros_like(x); s=0.0
    for i,v in enumerate(x): s=(1-a)*v+a*s; y[i]=s
    return y
def hp(x,fc): return x-lp(x,fc)
def t(d): return np.arange(int(SR*d))/SR
def noise(n,rng): return rng.standard_normal(n)
def modal(d,modes,rng,jit=0.02):
    tt=t(d); y=np.zeros_like(tt)
    for f,dec,amp in modes:
        f*=1+rng.uniform(-jit,jit)
        y+=amp*np.sin(2*np.pi*f*tt+rng.uniform(0,6.28))*np.exp(-tt*dec)
    return y
def thump(d,f0,f1,dec,amp=1):
    tt=t(d); f=f1+(f0-f1)*np.exp(-tt*40); ph=2*np.pi*np.cumsum(f)/SR
    return amp*np.sin(ph)*np.exp(-tt*dec)
def click(d,rng,fc,dec,amp=1):
    tt=t(d); return amp*lp(noise(len(tt),rng),fc)*np.exp(-tt*dec)
def mix(d,*layers):
    n=int(SR*d); y=np.zeros(n)
    for off,l in layers:
        o=int(off*SR); m=min(len(l),n-o)
        if m>0: y[o:o+m]+=l[:m]
    return y
def save(p,y,peak=0.85):
    y=np.tanh(y*1.2); y=y/ (np.abs(y).max()+1e-9)*peak
    n=len(y); f=min(200,n//4); y[-f:]*=np.linspace(1,0,f)
    w=wave.open(A+p,'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
    w.writeframes((y*32767).astype('<i2').tobytes()); w.close()
def rb(seed): return np.random.default_rng(seed)

def engine(seed):
    r=rb(seed); d=1.1
    body=thump(d,95,48,9,1.2)
    metal=modal(d,[(180,7,.5),(310,9,.4),(470,12,.35),(820,16,.25),(1300,22,.15)],r)
    clank=hp(click(.15,r,6000,60,.8),800)
    lo=lp(noise(int(SR*.25),r),400)*np.exp(-t(.25)*18)*1.2
    rattle=mix(d,(.09,modal(.4,[(240,14,.3),(520,18,.2)],r)*0.7),(.17,click(.1,r,4000,50,.3)))
    return mix(d,(0,body),(0,metal*.6),(0,clank),(0,lo),(0,rattle))
def metal_heavy(seed,d=.8,base=150):
    r=rb(seed)
    return mix(d,(0,thump(d,base*1.3,base*.45,12,1)),(0,modal(d,[(base*1.6,9,.5),(base*2.9,12,.4),(base*5,18,.3),(base*8.3,25,.2)],r)*.7),(0,hp(click(.08,r,7000,90,.7),1000)))
def metal_small(seed,base=700,d=.5):
    r=rb(seed)
    return mix(d,(0,modal(d,[(base,14,.6),(base*2.4,20,.4),(base*4.1,30,.3),(base*6.3,40,.2)],r,.05)),(0,hp(click(.04,r,9000,150,.8),1500)),(0,thump(d,200,120,40,.3)))
def crate(seed):
    r=rb(seed);d=.6
    return mix(d,(0,thump(d,160,70,16,1)),(0,lp(noise(int(SR*.2),r),1800)*np.exp(-t(.2)*25)*.8),(0,modal(d,[(300,18,.3),(560,25,.2)],r)),(.07,lp(noise(int(SR*.1),r),1200)*np.exp(-t(.1)*40)*.35))
def jerry(seed):
    r=rb(seed);d=.8
    return mix(d,(0,thump(d,130,85,10,.8)),(0,modal(d,[(220,6,.6),(360,8,.4),(640,12,.3)],r,.04)),(0,lp(noise(int(SR*.1),r),2500)*np.exp(-t(.1)*40)*.6))
def plastic(seed):
    r=rb(seed);d=.35
    return mix(d,(0,modal(d,[(420,25,.5),(900,35,.3),(1700,50,.2)],r,.05)),(0,lp(noise(int(SR*.06),r),3500)*np.exp(-t(.06)*70)*.7),(0,thump(d,220,150,50,.5)))
def tire(seed):
    r=rb(seed);d=.7
    return mix(d,(0,thump(d,110,60,10,1)),(0,lp(noise(int(SR*.15),r),600)*np.exp(-t(.15)*22)*.7),(.2,thump(.4,90,55,14,.4)),(.38,thump(.3,80,50,18,.2)))
def glass(seed):
    r=rb(seed);d=.9
    return mix(d,(0,modal(d,[(2400,7,.5),(3700,9,.4),(5300,12,.3),(6900,16,.2)],r,.03)),(0,hp(click(.02,r,10000,300,.6),3000)))
def pickup():
    r=rb(1);d=.2
    return mix(d,(0,lp(noise(int(SR*.12),r),2000)*np.exp(-t(.12)*30)*.5),(0,thump(d,200,140,40,.5)),(0,hp(click(.02,r,6000,200,.4),1000)))
def scrape():
    r=rb(2);d=.8; n=int(SR*d); tt=t(d)
    x=lp(noise(n,r),1400)-lp(noise(n,r),200)
    x*=(0.5+0.5*np.abs(lp(noise(n,r),30))/ (np.abs(lp(noise(n,r),30)).max()+1e-9)*4)
    env=np.minimum(1,tt*20)*np.minimum(1,(d-tt)*12)
    return x*env
def cap_drop(): return metal_small(9,1100,.6)
def cap_slam():
    r=rb(10)
    return mix(.45,(0,metal_small(11,520,.45)),(0,thump(.45,170,90,25,.7)),(0,hp(click(.03,r,8000,200,.8),1500)))
save("Props/prop_drop_engine_heavy.wav",engine(1))
save("Props/prop_drop_metal_heavy.wav",metal_heavy(2))
save("Props/prop_drop_metal_small_01.wav",metal_small(3,700))
save("Props/prop_drop_metal_small_02.wav",metal_small(4,950))
save("Props/prop_drop_crate_01.wav",crate(5)); save("Props/prop_drop_crate_02.wav",crate(6))
save("Props/prop_drop_jerrycan_01.wav",jerry(7)); save("Props/prop_drop_jerrycan_02.wav",jerry(8))
save("Props/prop_drop_plastic_01.wav",plastic(9)); save("Props/prop_drop_plastic_02.wav",plastic(10))
save("Props/prop_drop_tire_01.wav",tire(11)); save("Props/prop_drop_tire_02.wav",tire(12))
save("Props/prop_drop_glass_clink.wav",glass(13))
save("Props/prop_pickup_generic.wav",pickup(),.6)
save("Props/prop_collision_scrape_soft.wav",scrape(),.6)
save("DoorsAndCaps/cap_drop_metal.wav",cap_drop())
save("DoorsAndCaps/cap_slam_metal.wav",cap_slam())
print("ok")
