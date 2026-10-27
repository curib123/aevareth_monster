"""Original Aevareth chamber-score sessions and offline SoundFont render.

No prerecorded melodies or loops. Cue melodies/harmony below are editable scale
degrees. Exported JSON and Standard MIDI retain every authored note/part.
Run using the isolated AudioProduction/.venv Python; ffmpeg must be on PATH.
"""
from __future__ import annotations
import argparse, hashlib, json, math, re, shutil, subprocess
from pathlib import Path
import numpy as np
import soundfile as sf
import mido
import tinysoundfont

ROOT = Path(__file__).resolve().parents[2]
WORK = ROOT / 'AudioProduction'
SOURCE = ROOT / 'tools/audio-production/sessions'
# Legacy arrangements remain reproducible without overwriting the user's preferred active OST.
DEST = WORK / 'LegacyMusicCandidates/Music'
RATE = 48000
SOUNDFONT = WORK / 'GeneralUser-GS/GeneralUser-GS.sf2'
MODES = {'dorian':[0,2,3,5,7,9,10], 'minor':[0,2,3,5,7,8,10],
         'lydian':[0,2,4,6,7,9,11], 'major':[0,2,4,5,7,9,11],
         'mixolydian':[0,2,4,5,7,9,10]}
# id, bpm, tonic MIDI, mode, bars, lead GM program, color, harmonic roots,
# original A and B melodic phrases (zero-based scale degrees).
SLATE = [
('bgm_home_lanternrest',78,62,'dorian',48,73,24,[0,3,5,0,2,3,4,0],[0,1,2,4,3,2,1,0,2,3,5,4,2,1,0,0],[4,5,6,5,3,4,2,1,3,4,2,0,1,2,1,0]),
('bgm_world_verdant_reach',78,62,'dorian',40,73,24,[0,3,0,5,2,3,4,0],[0,1,2,4,3,5,4,2,1,3,2,0,1,2,4,3],[5,4,6,5,3,2,4,5,3,1,2,0,2,1,0,0]),
('bgm_battle_wild',116,62,'dorian',56,40,15,[0,5,3,4,0,2,5,4],[0,2,1,4,3,2,4,5,4,2,0,1,3,2,1,0],[4,5,6,4,2,3,5,4,3,1,2,4,5,3,1,0]),
('bgm_title_lanterns_at_dawn',76,60,'lydian',40,73,19,[0,4,5,3,0,2,3,4],[0,1,2,4,3,2,5,4,6,5,4,2,3,1,2,0],[2,4,5,6,4,3,2,1,3,5,4,2,1,2,1,0]),
('bgm_character_oath',72,57,'dorian',32,24,11,[0,3,5,0,2,5,3,4],[0,2,1,0,4,3,2,1,2,4,3,5,4,2,1,0],[5,4,2,3,1,2,4,3,2,0,1,3,2,1,0,0]),
('bgm_starter_first_bond',80,65,'major',40,73,45,[0,5,3,4,0,2,3,0],[0,1,2,4,3,2,0,2,5,4,2,1,3,2,1,0],[4,5,4,6,5,2,3,4,5,3,2,0,1,2,1,0]),
('bgm_atlas_ten_seals',84,67,'mixolydian',40,71,15,[0,5,3,0,4,2,3,4],[0,4,3,2,1,2,5,4,2,3,4,6,5,3,1,0],[4,6,5,3,4,2,1,3,5,4,2,0,2,1,3,0]),
('bgm_codex_pages_of_concord',72,60,'major',32,24,11,[0,2,3,4,5,3,4,0],[2,1,0,4,3,2,1,3,2,0,1,2,4,3,1,0],[5,3,4,2,3,1,2,0,2,4,5,3,2,1,0,0]),
('bgm_world_tideglass_coast',72,62,'mixolydian',40,68,11,[0,4,5,3,0,2,3,4],[4,2,1,0,2,4,5,4,3,1,2,0,1,3,2,0],[5,6,4,5,3,2,4,3,1,2,0,2,4,2,1,0]),
('bgm_world_emberfall_peaks',94,64,'minor',48,69,15,[0,5,3,6,0,2,3,4],[0,2,3,4,2,1,0,2,5,4,3,2,1,3,2,0],[4,6,5,4,3,5,4,2,3,1,2,4,3,2,1,0]),
('bgm_world_zephyr_heights',82,67,'lydian',40,74,11,[0,1,4,3,5,2,3,4],[2,4,5,6,4,3,2,0,1,3,4,5,3,2,1,0],[6,5,4,2,3,5,6,4,5,3,2,1,0,2,1,0]),
('bgm_world_stormforge_reach',96,59,'dorian',48,15,45,[0,2,5,3,0,6,3,4],[0,2,4,1,3,5,2,4,6,4,3,1,2,4,1,0],[4,3,5,6,4,2,3,5,4,1,2,0,3,2,1,0]),
('bgm_world_frostveil_expanse',62,65,'minor',32,11,52,[0,5,2,3,0,6,3,4],[4,3,1,2,0,2,4,3,5,4,2,1,3,2,1,0],[6,4,5,3,4,2,0,1,3,4,2,0,2,1,0,0]),
('bgm_world_dawnspire_sanctuary',74,60,'lydian',40,52,19,[0,3,1,4,5,2,3,0],[0,1,2,4,3,4,5,2,3,1,2,0,2,4,3,0],[4,6,5,3,4,5,2,3,5,4,2,1,3,2,1,0]),
('bgm_world_umbral_hollow',66,57,'minor',32,42,52,[0,5,2,6,0,3,4,0],[0,2,1,3,2,0,-1,1,2,4,3,1,0,2,1,0],[4,3,5,4,2,1,3,2,0,1,2,4,3,1,0,-1]),
('bgm_world_venomfen_marsh',72,60,'dorian',40,75,45,[0,2,3,5,0,6,3,4],[0,1,3,2,4,3,1,0,2,3,5,4,2,1,3,0],[5,4,6,3,4,2,3,1,2,0,1,3,2,1,0,0]),
('bgm_world_astral_reverie',70,64,'lydian',40,10,52,[0,1,5,4,2,3,1,0],[2,4,3,6,5,4,2,1,3,5,4,2,0,2,1,0],[6,5,3,4,2,5,4,1,2,3,5,4,2,1,0,0]),
('bgm_battle_trainer',112,57,'dorian',52,41,60,[0,3,2,4,0,5,3,4],[0,2,4,3,1,2,5,4,6,4,2,3,5,3,1,0],[4,5,3,6,4,2,1,3,2,5,4,2,3,1,2,0]),
('bgm_battle_guardian',104,62,'minor',56,42,60,[0,5,6,3,0,2,3,4],[0,1,2,4,3,2,5,4,6,5,3,4,2,1,3,0],[4,6,5,3,2,4,5,6,4,3,1,2,3,2,1,0]),
('bgm_battle_legendary',92,65,'lydian',48,68,52,[0,1,5,3,2,4,3,0],[0,2,4,6,5,3,4,2,1,3,5,4,2,1,3,0],[4,5,6,3,5,4,2,0,2,3,4,6,5,3,1,0]),
('bgm_battle_concord_tower',108,59,'dorian',56,40,19,[0,2,3,4,5,6,3,4],[0,2,1,3,5,4,2,4,6,5,3,2,4,3,1,0],[5,6,4,3,2,4,6,5,4,1,3,2,4,2,1,0]),
('bgm_battle_unanswered_star',96,64,'minor',64,42,52,[0,6,5,2,3,0,6,4],[0,1,2,4,3,6,5,4,2,3,1,0,-1,1,2,0],[4,6,5,3,4,2,5,6,4,2,3,1,2,4,1,0]),
('bgm_concord_tower_hall',78,59,'dorian',40,24,19,[0,3,2,5,4,0,3,4],[0,2,4,3,2,1,3,4,5,3,2,0,1,2,1,0],[4,5,6,4,3,5,2,4,3,1,2,0,2,1,3,0]),
('bgm_epilogue_concord_homecoming',76,62,'major',48,73,52,[0,5,3,4,2,5,3,0],[0,1,2,4,3,5,4,2,3,1,2,0,2,4,3,0],[4,5,6,5,3,4,2,1,3,5,4,2,1,2,1,0]),
('bgm_credits_lanterns_return',78,67,'major',48,71,24,[0,3,5,4,2,5,3,0],[0,2,1,4,3,2,5,4,6,5,3,1,2,4,1,0],[5,4,6,5,2,3,4,5,3,1,2,0,2,3,1,0]),
('bgm_loading_lantern_hum',60,62,'dorian',8,24,52,[0,3,5,0,0,2,4,0],[0,1,2,4,3,2,1,0,2,3,4,2,1,2,1,0],[4,3,2,1,2,0,1,2,3,2,1,0,2,1,0,0]),
]

def degree(n, tonic, mode):
    return tonic + MODES[mode][n % 7] + 12 * (n // 7)

def compose(spec):
    cue,bpm,tonic,mode,bars,lead,color,roots,phrase_a,phrase_b=spec
    battle = cue.startswith('bgm_battle')
    sparse = any(s in cue for s in ('hollow','frostveil','loading','codex'))
    voices = [('melody',lead,.18,.46),('harp',46,-.34,.36),
              ('lute',24,-.15,.31),('viola',48,.27,.23),
              ('bass',43,0,.29),('color',color,.42,.16)]
    tracks = [{'name':n,'program':p,'pan':pan,'gain':g,'notes':[]} for n,p,pan,g in voices]
    def add(t, beat, dur, deg, vel=64, octave=0):
        # Fixed deterministic microtiming, never random pitch generation.
        i=len(tracks[t]['notes']); drift=0 if beat==0 else math.sin(i*1.73+t)*.013
        tracks[t]['notes'].append([round(max(0,beat+drift),5),round(dur,5),degree(deg,tonic+octave,mode),int(vel+3*math.sin(i*1.13))])
    for bar in range(bars):
        section=(bar//8)%4  # A, A developed, B, A return with altered cadences
        root=roots[bar%8]
        if section==2: root=roots[(bar+3)%8]
        harmony=[root,root+2,root+4,root+8]
        dynamic=1 if section!=2 else 1.08
        # Bass is centered and quiet, root/fifth give modal movement.
        add(4,bar*4,3.8,root,49,-24)
        if battle: add(4,bar*4+2,1.7,root+4,43,-24)
        # Unhurried spread voicings; no constant high string tutti.
        for k,d in enumerate([root,root+4,root+8]):
            add(3,bar*4+k*.04,3.68,d,round((40 if sparse else 46)*dynamic),-12)
        # Harp and nylon-guitar lute alternate broken-chord rhythmic figures.
        harp_rhythm=[0,1.5,2.5] if not battle else [0,.75,1.5,2.5,3.25]
        if sparse: harp_rhythm=[.25,2.5]
        for k,b in enumerate(harp_rhythm):
            add(1,bar*4+b,1.25,harmony[(k+bar//2)%4],48+(bar%3)*2)
        if bar%4!=3 or battle:
            for k,b in enumerate([.5,2,3] if battle else [1,3]):
                add(2,bar*4+b,.8,harmony[(k+1)%4],46,-12)
        # Two four-bar sentences per 8-bar phrase; final bar breathes.
        melody=phrase_b if section==2 else phrase_a
        idx=(bar%8)*2
        phrase=[melody[idx],melody[idx+1]]
        if section==1 and bar%4<2: phrase=[d+(2 if bar%4==1 else 0) for d in phrase]
        if section==3 and bar%8==6: phrase=[2,1]
        if section==3 and bar%8==7: phrase=[0,0]
        rhythm=([.25,1.75],[1.3,1.7]) if bar%2==0 else ([.5,2.25],[1.4,1.1])
        if battle: rhythm=([.25,2],[1.35,1.5])
        # Full melodic rests for reading and natural phrasing every fourth bar.
        if bar%4!=3 and (not sparse or bar%2==0):
            for k,d in enumerate(phrase):
                add(0,bar*4+rhythm[0][k],rhythm[1][k],d,round((61 if not battle else 68)*dynamic))
            if battle and bar%4==2:
                add(0,bar*4+3.5,.35,phrase[-1]+1,58)
        elif bar%8==3:
            add(0,bar*4+.2,2.3,phrase[0],53)
        # Delicate answering line occupies breaths, not a repeated bell attack.
        if bar%4==3 and not sparse:
            add(5,bar*4+.5,1.6,phrase[0]+(0 if color in [19,52,60] else 7),43)
            add(5,bar*4+2.5,1.25,phrase[1],39)
        elif bar%8==0 and color in [19,52]:
            for d in [root,root+4]: add(5,bar*4,7.7,d,37,-12)
    if battle or any(s in cue for s in ('emberfall','stormforge','venomfen')):
        tracks.append({'name':'frame_drum','program':115,'pan':-.1,'gain':.15,'notes':[]})
        for bar in range(bars):
            if 'unanswered' in cue and bar<8: continue
            for k,b in enumerate([0,2,3.5] if battle else [0,2.5]):
                tracks[-1]['notes'].append([bar*4+b,.24,43 if k==0 else 48,48 if k==0 else 33])
    duration=round(bars*4*60/bpm*RATE)/RATE
    return {'id':cue,'bpm':bpm,'tonicMidi':tonic,'mode':mode,'meter':[4,4], 'bars':bars,
            'loop':True,'durationSeconds':duration,'loopStartSample':0,'loopEndSample':round(duration*RATE),
            'form':'A (8 bars), A developed (8), B (8), A return (8), extended return as needed',
            'transitionIntroBars':2,'tracks':tracks,'version':1}

def short_score(cue,bpm,tonic,mode,duration,melody,kind):
    tracks=[]
    for name,program,pan,gain in [('melody',73,0,.48),('harp',46,-.25,.42),('viola',48,.25,.28)]:
        tracks.append({'name':name,'program':program,'pan':pan,'gain':gain,'notes':[]})
    beatsec=60/bpm
    for b,d,dur in melody: tracks[0]['notes'].append([b,dur,degree(d,tonic,mode),67])
    finalbeat=max(1,(duration-2)/beatsec)
    for b in np.arange(0,finalbeat,.5):
        tracks[1]['notes'].append([round(float(b),3),.75,degree([0,4,7,9][int(b*2)%4],tonic-12,mode),51])
    for d in [0,2,4]: tracks[2]['notes'].append([0,finalbeat,degree(d,tonic-12,mode),43])
    return {'id':cue,'bpm':bpm,'tonicMidi':tonic,'mode':mode,'bars':None,'loop':False,
            'durationSeconds':duration,'form':kind,'version':1,'tracks':tracks}

def export_session(session):
    SOURCE.mkdir(parents=True,exist_ok=True)
    (SOURCE/(session['id']+'.json')).write_text(json.dumps(session,indent=2)+'\n')
    midi=mido.MidiFile(type=1,ticks_per_beat=960)
    tempo=mido.MidiTrack(); midi.tracks.append(tempo)
    tempo.append(mido.MetaMessage('set_tempo',tempo=mido.bpm2tempo(session['bpm'])))
    tempo.append(mido.MetaMessage('time_signature',numerator=4,denominator=4))
    for channel,track in enumerate(session['tracks']):
        mt=mido.MidiTrack();midi.tracks.append(mt)
        mt.append(mido.MetaMessage('track_name',name=track['name']))
        mt.append(mido.Message('program_change',channel=channel,program=track['program']))
        mt.append(mido.Message('control_change',channel=channel,control=10,value=round((track['pan']+1)*63.5)))
        ev=[]
        for beat,dur,key,vel in track['notes']:
            ev.extend([(round(beat*960),1,key,vel),(round((beat+dur)*960),0,key,0)])
        last=0
        for tick,on,key,vel in sorted(ev):
            mt.append(mido.Message('note_on' if on else 'note_off',channel=channel,note=key,velocity=vel,time=tick-last));last=tick
    midi.save(str(SOURCE/(session['id']+'.mid')))

def render_track(session, track):
    seconds=session['durationSeconds']; n=round(seconds*RATE); tail=RATE*8
    data=np.zeros((n+tail,2),np.float32)
    synth=tinysoundfont.Synth(gain=-8,samplerate=RATE)
    sfid=synth.sfload(str(SOUNDFONT));synth.program_select(0,sfid,0,track['program'])
    synth.control_change(0,10,round((track['pan']+1)*63.5))
    events=[]; beatsec=60/session['bpm']
    for beat,dur,key,vel in track['notes']:
        a=round(beat*beatsec*RATE); b=round((beat+dur)*beatsec*RATE)
        events.extend([(a,1,key,vel),(min(n-1,b),0,key,0)])
    cursor=0
    for pos,on,key,vel in sorted(events)+[(n+tail,2,0,0)]:
        if pos>cursor:
            data[cursor:pos]=np.frombuffer(synth.generate_simple(pos-cursor),dtype=np.float32).reshape(-1,2)
            cursor=pos
        if on==1:synth.noteon(0,key,vel)
        elif on==0:synth.noteoff(0,key)
    synth.sfunload(sfid)
    if session['loop']:
        data[:tail]+=data[n:n+tail]; data=data[:n]
    else: data=data[:n]
    # Diffuse chamber early reflections, circular for looping scores.
    wet=np.zeros_like(data)
    for k in range(1,19):
        shift=round(RATE*(.047*k+.009*(k%3)))
        coeff=.085*math.exp(-k/5)
        if session['loop']: wet+=np.roll(data[:,::-1] if k%2 else data,shift,axis=0)*coeff
        else: wet[shift:]+=(data[:-shift,::-1] if k%2 else data[:-shift])*coeff
    result=(data+wet)*track['gain']
    if not session['loop']:
        fade=min(RATE*2,len(result)//3); result[-fade:]*=np.linspace(1,0,fade)[:,None]
        result[:240]*=np.linspace(0,1,240)[:,None]
    return result

def ffmpeg(*args):
    return subprocess.run([shutil.which('ffmpeg'),'-hide_banner','-nostdin',*map(str,args)],capture_output=True,text=True,check=True)

def render(session):
    cue=session['id']; DEST.mkdir(parents=True,exist_ok=True)
    for sub in ['masters','stems','tmp']: (WORK/sub).mkdir(parents=True,exist_ok=True)
    n=round(session['durationSeconds']*RATE);mix=np.zeros((n,2),np.float32)
    stemfiles=[]
    for track in session['tracks']:
        data=render_track(session,track); mix+=data
        path=WORK/'stems'/f"{cue}__{track['name']}.wav"
        sf.write(path,data,RATE,subtype='PCM_24'); stemfiles.append(str(path.relative_to(ROOT)))
    premaster=WORK/'tmp'/f'{cue}.wav';sf.write(premaster,mix,RATE,subtype='FLOAT')
    target=-23 if session['loop'] else -20
    measure=ffmpeg('-i',premaster,'-af',f'loudnorm=I={target}:TP=-3:LRA=9:print_format=json','-f','null','-')
    match=re.search(r'\{\s*"input_i".*?\}',measure.stderr,re.S); stats=json.loads(match.group(0))
    # Constant gain keeps loop endpoints and dynamics identical. True peak cap is
    # more conservative than a limiter and avoids pumping/period mismatch.
    gain_db=min(target-float(stats['input_i']),-3-float(stats['input_tp']))
    mastered=mix*(10**(gain_db/20))
    master=WORK/'masters'/f'{cue}.wav';sf.write(master,mastered,RATE,subtype='PCM_24')
    output=DEST/(cue+'.ogg')
    ffmpeg('-y','-i',master,'-c:a','libvorbis','-q:a','5','-ar',RATE,'-fflags','+bitexact',output)
    encoded=ffmpeg('-i',output,'-af','loudnorm=I=-23:TP=-3:LRA=9:print_format=json','-f','null','-')
    enc=json.loads(re.search(r'\{\s*"input_i".*?\}',encoded.stderr,re.S).group(0))
    deltas=np.abs(np.diff(mastered,axis=0));wrap=float(np.max(np.abs(mastered[0]-mastered[-1])))
    report={'id':cue,'durationSeconds':n/RATE,'sampleRate':RATE,'masterBitDepth':24,'loop':session['loop'],
       'masterGainDb':gain_db,'encodedLufsI':float(enc['input_i']),'encodedTruePeakDbtp':float(enc['input_tp']),
       'loopBoundaryJump':wrap,'adjacentJumpP999':float(np.percentile(deltas,99.9)),
       'noClipping':float(np.max(np.abs(mastered)))<1,'master':str(master.relative_to(ROOT)),
       'stems':stemfiles,'oggBytes':output.stat().st_size,'oggSha256':hashlib.sha256(output.read_bytes()).hexdigest(),
       'noteCount':sum(len(t['notes']) for t in session['tracks']),'bitexactContainer':True}
    qa=ROOT/'tools/audio-production/measurements';qa.mkdir(exist_ok=True)
    (qa/(cue+'.json')).write_text(json.dumps(report,indent=2)+'\n')
    premaster.unlink()
    print(json.dumps({k:report[k] for k in ['id','durationSeconds','encodedLufsI','encodedTruePeakDbtp','oggBytes']}),flush=True)
    return report

def sessions():
    result=[compose(s) for s in SLATE]
    result += [
      short_score('score_first_journey_8s',90,62,'dorian',8,[(0,0,.7),(1,1,.7),(2,2,1),(3.5,4,1.1),(5,3,1.3),(7,0,2)],'0–2 lantern; 2–5 road; 5–8 gentle resolution; immediately skippable'),
      short_score('stinger_battle_entry',120,62,'dorian',2.2,[(0,0,.35),(.5,1,.3),(1,4,.5)],'short open dominant gesture'),
      short_score('stinger_battle_victory',100,62,'major',4.5,[(0,0,.4),(.7,2,.4),(1.4,4,.55),(2.3,7,1.4)],'rising resolution'),
      short_score('stinger_battle_defeat',72,57,'minor',4.8,[(0,4,.7),(1,2,.8),(2,0,1.2)],'quiet descending resolution'),
      short_score('stinger_realm_unlock',90,67,'lydian',4.2,[(0,0,.4),(.65,1,.4),(1.3,2,.4),(2,4,.5),(2.8,3,1.1)],'five-note Lantern seal')]
    return result

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--only',nargs='*');parser.add_argument('--source-only',action='store_true');parser.add_argument('--skip-existing',action='store_true');parser.add_argument('--session-json',type=Path);parser.add_argument('--normalize-existing-containers',action='store_true');args=parser.parse_args()
    if args.normalize_existing_containers:
        for session in sessions():
            cue=session['id'];output=DEST/(cue+'.ogg');temporary=WORK/'tmp'/(cue+'.ogg')
            before,rate=sf.read(output,dtype='float32',always_2d=True)
            ffmpeg('-y','-i',WORK/'masters'/(cue+'.wav'),'-c:a','libvorbis','-q:a','5','-ar',RATE,'-fflags','+bitexact',temporary)
            after,newrate=sf.read(temporary,dtype='float32',always_2d=True)
            if rate!=newrate or not np.array_equal(before,after):
                raise ValueError(cue+': decoded payload changed; retain original and investigate')
            temporary.replace(output)
            path=ROOT/'tools/audio-production/measurements'/(cue+'.json');report=json.loads(path.read_text())
            report['oggSha256']=hashlib.sha256(output.read_bytes()).hexdigest();report['oggBytes']=output.stat().st_size
            report['bitexactContainer']=True;report['containerNormalizationDecodedAudioIdentical']=True
            path.write_text(json.dumps(report,indent=2)+'\n')
            print(cue+': bitexact container, identical decoded audio',flush=True)
        return
    if args.session_json:
        session=json.loads(args.session_json.read_text())
        export_session(session)
        if not args.source_only: render(session)
        return
    all_sessions=sessions()
    for session in all_sessions: export_session(session)
    catalog={'cues':[{'id':s['id'],'resource':'Aevareth/Audio/Music/'+s['id'],'loop':s['loop'],'gain':1,'durationSeconds':s['durationSeconds']} for s in all_sessions]}
    DEST.parent.mkdir(parents=True,exist_ok=True)
    (DEST.parent/'MusicCatalog.json').write_text(json.dumps(catalog,indent=2)+'\n')
    if args.source_only:return
    for session in all_sessions:
        if args.only and session['id'] not in args.only: continue
        if args.skip_existing and (DEST/(session['id']+'.ogg')).exists():continue
        render(session)

if __name__=='__main__':main()
