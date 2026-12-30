"""Generate only a synthetic profile, next to the adapter test executable."""
import datetime as dt, json, sqlite3, pathlib,sys
root=pathlib.Path(sys.argv[1]).resolve()/'test-profile'
now=dt.datetime.now(dt.timezone.utc)-dt.timedelta(seconds=10)
stamp=now.isoformat(timespec="milliseconds").replace("+00:00","Z")
ms=int(now.timestamp()*1000)
def write(p,s):
    p=root/p;p.parent.mkdir(exist_ok=True,parents=True);p.write_text(s,encoding="utf-8")
def events(p,*rows):write(p,''.join(json.dumps(r,ensure_ascii=False)+'\n' for r in rows))
# Installation markers without any session content.
(root/'.codex'/'sessions').mkdir(parents=True,exist_ok=True)
(root/'Roaming'/'WorkBuddy AI').mkdir(parents=True,exist_ok=True)
def sql(p,commands,rows):
    p=root/p;p.parent.mkdir(exist_ok=True,parents=True)
    if p.exists():raise RuntimeError("Use a new test destination for each run")
    with sqlite3.connect(p) as con:
        con.executescript(commands)
        for table,row in rows:con.execute("insert into "+table+" values ("+','.join('?'*len(row))+")",row)
events('.claude/projects/project-a/claude-demo.jsonl',
       dict(type="user",timestamp=stamp,message=dict(content="测试工程")),
       dict(type="assistant",timestamp=stamp,message=dict(stop_reason="tool_use",content=[dict(type="tool_use",id="call1",name="AskUserQuestion",input=dict(questions=[dict(question="请选择测试目录")]))])))
events('.cursor/projects/work/agent-transcripts/cursor-demo/cursor-demo.jsonl',
       dict(role="user",message=dict(content=[{"type":"text","text":"旧名称"}])),dict(type="turn_ended",status="success"))
sql('Roaming/Cursor/User/globalStorage/state.vscdb',
    'create table cursorDiskKV(key text primary key,value text);',
    [('cursorDiskKV',('composerData:cursor-demo',json.dumps(dict(status='completed',name='索引名称',lastUpdatedAt=ms,hasUnreadMessages=True))))])
write('.office-raccoon/agent/logs/box-agent.log',stamp+' [INFO] session/prompt  session_id=alpha  message=start\n'+stamp+' [INFO] session/done  session_id=alpha  upstream_session_id=raccoon-demo  stop_reason=waiting_for_user  duration_ms=105\n')
sql('.office-raccoon/user-data/local-chat.sqlite3',
    'create table sessions(id,title,last_chatted_at_ms,available,chat_type);create table messages(session_id,role,active,visible,seq);',
    [('sessions',("raccoon-demo","浣熊任务",ms,1,'local_agent'))])
sql('.gemini/antigravity/conversation_summaries.db',
    'create table conversation_summaries(conversation_id,title,status,last_modified_time,step_count,not_fully_idle,killed,last_user_input_step_index,parent_conversation_id);',
    [('conversation_summaries',(str(i),'AG'+str(i),'CASCADE_RUN_STATUS_'+s,stamp,5,b,k,1,parent)) for i,(s,b,k,parent) in enumerate([('RUNNING',1,0,''),('IDLE',0,0,''),('IDLE',1,0,''),('IDLE',0,1,''),('RUNNING',1,0,'parent')])])
write('.gemini/projects.json','{}')
for folder,session in [('old','old-id'),('live','active-id')]:
    base='Roaming/Trae CN/User/workspaceStorage/'+folder
    write(base+'/workspace.json',json.dumps(dict(folder='vscode-remote://ssh-remote+node-a/'+folder+'/report')))
    sql(base+'/state.vscdb','create table ItemTable(key,value);',[('ItemTable',('ai-chat-v2.lastActiveSessionId',session))])
write('Roaming/Trae CN/User/globalStorage/storage.json',json.dumps({'windowsState':{'openedWindows':[{'folder':'vscode-remote://ssh-remote+node-a/live/report'}]}}))
ws='Roaming/Cursor/User/workspaceStorage/abc'
write(ws+'/workspace.json',json.dumps(dict(folder='file:///C:/Test/Project')))
sql(ws+'/state.vscdb','create table ItemTable(key,value);',[('ItemTable',('composer.composerData',json.dumps(dict(selectedComposerIds=['composer-A'],lastFocusedComposerIds=['composer-A']))))])

# Synthetic DSH write batches. Each selection must use its own timestamp.
import struct
def varint(n):
    return bytes([(n&127)|128])+varint(n>>7) if n>=128 else bytes([n])
def field(b):return varint(len(b))+b
def batch(seq,*items):
    data=struct.pack('<QI',seq,len(items))+b''.join(b'\1'+field(k)+field(v) for k,v in items)
    return struct.pack('<IHB',0,len(data),1)+data
def selected(num):
    return b'_dsh-app://app\0\1dsh.sessions.current',b'\1{"sessionId":"session-'+str(num).encode()*8+b'-1234-4321-8888-000000123456"}'
def timestamp(year):
    micros=(dt.datetime(year,1,1)-dt.datetime(1601,1,1)).days*86400000000
    return b'META:dsh-app://app',b'\x08'+varint(micros)+b'\x10\x10'
journal=root/'Roaming/@deepseek-ai/dsh-desktop/Local Storage/leveldb/000007.log'
journal.parent.mkdir(parents=True,exist_ok=True)
journal.write_bytes(batch(1,selected(1),timestamp(2025))+
                    batch(3,selected(2))+batch(4,timestamp(2025))+
                    batch(5,timestamp(2024),selected(3)))
events('.gemini/tmp/example/chats/session-demo.jsonl',dict(sessionId="gemini-demo"),dict(type="user",timestamp=stamp,content="样例任务"),dict(type="gemini",timestamp=stamp,toolCalls=[dict(name="shell",status="awaiting_approval")]))
