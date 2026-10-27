"""Preserve supplied OGGs and arrange the missing states from supplied MIDI.

All writes are limited to this source package, ignored AudioProduction/UserOST,
the existing 31 music OGG paths and their MusicCatalog.json. No metadata writes.
"""
from pathlib import Path
from collections import defaultdict,deque
import argparse,hashlib,json,math,re,shutil,subprocess
import numpy as np
import soundfile as sf
import mido,tinysoundfont

ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'tools/ost-integration'
AUDIT=json.loads((OUT/'supplied-audit.json').read_text());LOCAL=ROOT/AUDIT['extraction']
WORK=LOCAL/'adapted';RATE=48000
BASE=ROOT/'Assets/_Aevareth_Monster_Realm/Resources/Aevareth/Audio'
DEST=BASE/'Music';FONT=ROOT/'AudioProduction/GeneralUser-GS/GeneralUser-GS.sf2'
MAP={'01_Home':'bgm_home_lanternrest','02_Nature':'bgm_world_verdant_reach','03_Fire':'bgm_world_emberfall_peaks',
 '04_Water':'bgm_world_tideglass_coast','05_Ice':'bgm_world_frostveil_expanse','06_Electric':'bgm_world_stormforge_reach',
 '07_Dark':'bgm_world_umbral_hollow','08_Light':'bgm_world_dawnspire_sanctuary','09_Air':'bgm_world_zephyr_heights',
 '10_Poison':'bgm_world_venomfen_marsh','11_Psychic':'bgm_world_astral_reverie','12_Battle':'bgm_battle_wild'}
# id, source MIDI, quarter-note BPM, bars, transposition, arrangement treatment.
GAPS=[
 ('bgm_title_lanterns_at_dawn','01_Home',108,32,0,'welcoming'),
 ('bgm_character_oath','04_Water',96,32,0,'intimate'),
 ('bgm_starter_first_bond','02_Nature',112,32,0,'tender'),
 ('bgm_atlas_ten_seals','09_Air',116,40,0,'journey'),
 ('bgm_codex_pages_of_concord','01_Home',102,32,0,'reading'),
 ('bgm_battle_trainer','12_Battle',144,40,0,'tactical'),
 ('bgm_battle_guardian','03_Fire',128,40,0,'guardian'),
 ('bgm_battle_legendary','11_Psychic',108,32,0,'mystical'),
 ('bgm_battle_concord_tower','12_Battle',148,40,0,'tower'),
 ('bgm_battle_unanswered_star','12_Battle',136,48,0,'superboss'),
 ('bgm_concord_tower_hall','12_Battle',128,24,0,'quiet-battle'),
 ('bgm_epilogue_concord_homecoming','01_Home',108,40,0,'homecoming'),
 ('bgm_credits_lanterns_return','01_Home',106,40,0,'return'),
 ('bgm_loading_lantern_hum','01_Home',106,16,0,'reading')]

def midi_parts(name):
    midi=mido.MidiFile(OUT/'supplied'/(name+'.mid'));bpm=120;meter=(4,4);parts=[]
    for tr in midi.tracks:
        tick=0;active=defaultdict(deque);notes=[];program=0;channel=0;title='';pan=0
        for msg in tr:
            tick+=msg.time;beat=tick/midi.ticks_per_beat
            if msg.type=='set_tempo':bpm=mido.tempo2bpm(msg.tempo)
            if msg.type=='time_signature':meter=(msg.numerator,msg.denominator)
            if msg.type=='track_name':title=msg.name
            if msg.type=='program_change':program=msg.program;channel=msg.channel
            if msg.type=='note_on' and msg.velocity:active[(msg.channel,msg.note)].append((beat,msg.velocity))
            if msg.type=='note_off' or (msg.type=='note_on' and msg.velocity==0):
                queue=active[(msg.channel,msg.note)]
                if queue:
                    start,vel=queue.popleft();notes.append([start,max(.015,beat-start),msg.note,vel])
        if notes:parts.append({'name':title,'program':program,'channel':channel,'drums':channel==9,'notes':sorted(notes)})
    return parts,bpm,meter

def arrange(spec):
    cue,name,bpm,bars,transpose,treatment=spec;parts,_,meter=midi_parts(name)
    qbar=meter[0]*4/meter[1];source_bars=round(max(n[0]+n[1] for p in parts for n in p['notes'])/qbar)
    blocks=max(2,source_bars//8);sequence=[0,1,0,blocks-1,1,0]
    quiet=treatment in ['intimate','reading','quiet-battle'];battle=cue.startswith('bgm_battle_')
    gains=[.72,.47,.38,.28,.45,.20,.32,.25] if not battle else [.66,.37,.26,.27,.36,.25,.26,.22]
    pans=[-.08,-.25,.25,.08,0,.35,-.28,0]
    tracks=[]
    for index,part in enumerate(parts):
        track={k:v for k,v in part.items() if k!='notes'};track.update({'gain':gains[index],'pan':pans[index],'notes':[]})
        # Reference GM families retained, with context-appropriate lighter substitutions.
        if treatment in ['intimate','reading','quiet-battle'] and index==0:track['program']=46 if treatment=='intimate' else 24
        if treatment=='guardian' and index==0:track['program']=60
        if treatment=='tactical' and index==1:track['program']=24
        if treatment=='tower' and index==5:track['program']=60
        if treatment=='superboss' and index==3:track['program']=52
        if treatment=='homecoming' and index==3:track['program']=52
        if quiet and (part['drums'] or index==5):continue
        for target_bar in range(bars):
            target_block=target_bar//8;source_block=sequence[target_block%len(sequence)]%blocks
            source_bar=source_block*8+target_bar%8;lo=source_bar*qbar;hi=lo+qbar
            for beat,duration,key,vel in part['notes']:
                if not lo<=beat<hi:continue
                local=beat-lo;developed=target_block in [2,4]
                # A developed return: soften accompaniment and introduce phrase
                # rests/articulation rather than disruptive register leaps.
                if index==0 and target_bar%8==7 and local>qbar*.68:continue
                if quiet and index==0 and target_bar%4==3:continue
                if treatment=='superboss' and target_bar<8 and (part['drums'] or index==5):continue
                pitch=key+(0 if part['drums'] else transpose)
                if developed and index==0:duration*=.88;vel=round(vel*.94)
                if treatment=='superboss' and target_bar<8:vel=round(vel*.72)
                if quiet:vel=round(vel*.83)
                if developed and index in [1,2,3]:vel=round(vel*.9)
                track['notes'].append([round(target_bar*qbar+local,6),round(min(duration,hi-beat),6),pitch,max(1,min(110,vel))])
        tracks.append(track)
    duration=round(bars*qbar*60/bpm*RATE)/RATE
    return {'id':cue,'sourceMidi':name+'.mid','sourceArchiveSha256':AUDIT['archiveSha256'],'bpm':bpm,'beatsPerBar':meter[0],
     'beatUnit':meter[1],'bars':bars,'loop':True,'durationSeconds':duration,'treatment':treatment,
     'form':'8-bar source A; source B; developed A with articulation/density variation; source return; optional B/A extension',
     'tracks':tracks,'transitionSeconds':.65 if battle else 1.35}

def short(cue,name,bpm,duration,treatment):
    parts,_,meter=midi_parts(name);tracks=[]
    # Supplied melodic fingerprint, harmonized with its own source accompaniment.
    active_beats=max(1,(duration-1.0)*bpm/60)
    if cue=='score_first_journey_8s':active_beats=12
    for index in [0,1,2,3,4,6]:
        p=parts[index];notes=[]
        for beat,length,key,vel in p['notes']:
            if beat>=active_beats:continue
            notes.append([beat,min(length,active_beats-beat),key,round(vel*.83)])
        if index==0 and cue=='score_first_journey_8s':notes.append([11.6,1.0,62,63])
        tracks.append({'name':p['name'],'program':p['program'],'channel':p['channel'],'drums':False,'notes':notes,
                       'gain':[.6,.35,.3,.24,.32,.2,.26][index],'pan':[-.08,-.25,.25,.08,0,.35,-.28][index]})
    return {'id':cue,'sourceMidi':name+'.mid','sourceArchiveSha256':AUDIT['archiveSha256'],'bpm':bpm,'beatsPerBar':meter[0],
      'beatUnit':meter[1],'bars':None,'loop':False,'durationSeconds':duration,'treatment':treatment,'tracks':tracks,'transitionSeconds':.30}

def export(session):
    folder=OUT/'sessions';folder.mkdir(exist_ok=True)
    (folder/(session['id']+'.json')).write_text(json.dumps(session,indent=2)+'\n')
    midi=mido.MidiFile(type=1,ticks_per_beat=960);tempo=mido.MidiTrack();midi.tracks.append(tempo)
    tempo.append(mido.MetaMessage('set_tempo',tempo=mido.bpm2tempo(session['bpm'])))
    tempo.append(mido.MetaMessage('time_signature',numerator=session['beatsPerBar'],denominator=session['beatUnit']))
    for i,part in enumerate(session['tracks']):
        ch=9 if part['drums'] else i if i<9 else i+1;tr=mido.MidiTrack();midi.tracks.append(tr)
        tr.append(mido.MetaMessage('track_name',name=part['name']))
        tr.append(mido.Message('program_change',channel=ch,program=part['program']))
        tr.append(mido.Message('control_change',channel=ch,control=10,value=round((part['pan']+1)*63.5)))
        events=[]
        for b,d,k,v in part['notes']:events.extend([(round(b*960),1,k,v),(round((b+d)*960),0,k,0)])
        last=0
        for tick,on,key,vel in sorted(events):tr.append(mido.Message('note_on' if on else 'note_off',channel=ch,note=key,velocity=vel,time=tick-last));last=tick
    midi.save(folder/(session['id']+'.mid'))

def ffmpeg(*args):return subprocess.run([shutil.which('ffmpeg'),'-hide_banner','-nostdin',*map(str,args)],capture_output=True,text=True,check=True)
def loudness(path):
    result=ffmpeg('-i',path,'-af','loudnorm=I=-23:TP=-3:LRA=9:print_format=json','-f','null','-')
    return json.loads(re.search(r'\{\s*"input_i".*?\}',result.stderr,re.S).group(0))

def render_part(session,part):
    n=round(session['durationSeconds']*RATE);tail=RATE*5;data=np.zeros((n+tail,2),np.float32)
    s=tinysoundfont.Synth(gain=-8,samplerate=RATE);f=s.sfload(str(FONT));s.program_select(0,f,0,part['program'],is_drums=part['drums'])
    s.control_change(0,10,round((part['pan']+1)*63.5));events=[];beatseconds=60/session['bpm']
    for b,d,k,v in part['notes']:
        a=round(b*beatseconds*RATE);end=min(n-1,round((b+d)*beatseconds*RATE))
        if a<n:events.extend([(a,1,k,v),(end,0,k,0)])
    cursor=0
    for pos,on,key,vel in sorted(events)+[(n+tail,2,0,0)]:
        if pos>cursor:data[cursor:pos]=np.frombuffer(s.generate_simple(pos-cursor),np.float32).reshape(-1,2);cursor=pos
        if on==1:s.noteon(0,key,vel)
        elif on==0:s.noteoff(0,key)
    if session['loop']:data[:tail]+=data[n:n+tail]
    data=data[:n];wet=np.zeros_like(data)
    for k in range(1,12):
        shift=round(RATE*(.043*k+.007*(k%3)));coefficient=.065*math.exp(-k/4)
        if session['loop']:wet+=np.roll(data[:,::-1] if k%2 else data,shift,axis=0)*coefficient
        else:wet[shift:]+=(data[:-shift,::-1] if k%2 else data[:-shift])*coefficient
    result=(data+wet)*part['gain']
    if not session['loop']:
        fade=round(min(1.0,session['durationSeconds']/3)*RATE);result[-fade:]*=np.linspace(1,0,fade)[:,None]
        result[:240]*=np.linspace(0,1,240)[:,None]
    return result

def render(session):
    cue=session['id'];n=round(session['durationSeconds']*RATE);mix=np.zeros((n,2),np.float32)
    for folder in ['masters','stems','tmp']:(WORK/folder).mkdir(parents=True,exist_ok=True)
    stems=[]
    for i,part in enumerate(session['tracks']):
        data=render_part(session,part);mix+=data;p=WORK/'stems'/f'{cue}__{i:02d}.wav';sf.write(p,data,RATE,subtype='PCM_24');stems.append(str(p.relative_to(ROOT)))
    premaster=WORK/'tmp'/(cue+'.wav');sf.write(premaster,mix,RATE,subtype='FLOAT')
    stat=loudness(premaster);target=-23 if session['loop'] else -21
    gain_db=min(target-float(stat['input_i']),-4-float(stat['input_tp']))
    master=WORK/'masters'/(cue+'.wav');sf.write(master,mix*10**(gain_db/20),RATE,subtype='PCM_24')
    output=DEST/(cue+'.ogg');ffmpeg('-y','-i',master,'-c:a','libvorbis','-q:a','5','-ar',RATE,'-fflags','+bitexact',output)
    stat=loudness(output);premaster.unlink()
    row={'id':cue,'sourceKind':'adapted-supplied-midi','sourceMidi':session['sourceMidi'],'oggSha256':hashlib.sha256(output.read_bytes()).hexdigest(),
      'durationSeconds':len(mix)/RATE,'sampleRate':RATE,'loop':session['loop'],'lufsI':float(stat['input_i']),'truePeakDbtp':float(stat['input_tp']),
      'masterGainDb':gain_db,'catalogGain':1,'master':str(master.relative_to(ROOT)),'stems':stems,'bpm':session['bpm'],
      'beatsPerBar':session['beatsPerBar'],'beatUnit':session['beatUnit'],'transitionSeconds':session['transitionSeconds']}
    folder=OUT/'measurements';folder.mkdir(exist_ok=True);(folder/(cue+'.json')).write_text(json.dumps(row,indent=2)+'\n')
    print(json.dumps({k:row[k] for k in ['id','sourceMidi','durationSeconds','lufsI','truePeakDbtp','oggSha256']}),flush=True)

def all_sessions():
    return [arrange(s) for s in GAPS]+[
      short('score_first_journey_8s','01_Home',106,8,'8-second lantern-road echo; immediately skippable'),
      short('stinger_battle_entry','12_Battle',146,2.2,'reserved encounter gesture'),
      short('stinger_battle_victory','08_Light',103,4.5,'reserved luminous cadence'),
      short('stinger_battle_defeat','07_Dark',90,4.8,'reserved quiet descent'),
      short('stinger_realm_unlock','08_Light',103,4.2,'reserved seal flourish')]

def install_supplied():
    folder=OUT/'measurements';folder.mkdir(exist_ok=True)
    for source,cue in MAP.items():
        original=LOCAL/'Unity_OGG'/(source+'.ogg');shutil.copy2(original,DEST/(cue+'.ogg'))
        audit=next(t for t in AUDIT['tracks'] if t['filename']==source+'.ogg')
        parts,bpm,meter=midi_parts(source);gain=10**((-23-audit['lufsI'])/20)
        row={'id':cue,'sourceKind':'supplied-ogg-byte-identical','sourceFile':source+'.ogg','oggSha256':audit['sha256'],
          'durationSeconds':audit['durationSeconds'],'sampleRate':audit['sampleRate'],'loop':True,'lufsI':audit['lufsI'],
          'truePeakDbtp':audit['truePeakDbtp'],'catalogGain':gain,'effectiveLufsI':-23,
          'bpm':round(bpm),'beatsPerBar':meter[0],'beatUnit':meter[1],'transitionSeconds':.65 if source=='12_Battle' else 1.35}
        (folder/(cue+'.json')).write_text(json.dumps(row,indent=2)+'\n')
    print('Installed twelve byte-identical supplied OGGs; no metadata files touched',flush=True)

def catalog():
    document=json.loads((BASE/'MusicCatalog.json').read_text())
    for cue in document['cues']:
        row=json.loads((OUT/'measurements'/(cue['id']+'.json')).read_text())
        if not cue['loop']:
            row['transitionSeconds']=.30
            (OUT/'measurements'/(cue['id']+'.json')).write_text(json.dumps(row,indent=2)+'\n')
        cue.update({'gain':row['catalogGain'],'durationSeconds':row['durationSeconds'],'bpm':row['bpm'],
         'beatsPerBar':row['beatsPerBar'],'beatUnit':row['beatUnit'],'transitionSeconds':row['transitionSeconds']})
    (BASE/'MusicCatalog.json').write_text(json.dumps(document,indent=2)+'\n')
    print('Catalog updated:31 stable IDs/paths, actual durations, contextual fades, quarter-note BPM and meter',flush=True)

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--only',nargs='*');p.add_argument('--install-supplied',action='store_true');p.add_argument('--catalog',action='store_true');p.add_argument('--source-only',action='store_true');a=p.parse_args()
    if a.install_supplied:install_supplied()
    elif a.catalog:catalog()
    else:
        for session in all_sessions():
            export(session)
            if not a.source_only and (not a.only or session['id'] in a.only):render(session)
