import sys, tempfile, pathlib, subprocess, zipfile, os, shutil
root=pathlib.Path(__file__).resolve().parent
with tempfile.TemporaryDirectory() as tmp:
 os.chdir(tmp)
 def src(path,code):
    folder,name=path.rsplit('.',1)
    file=pathlib.Path(path.replace('.','/')+'.java')
    file.parent.mkdir(parents=True,exist_ok=True)
    file.write_text('package '+folder+'; public '+code,encoding='utf8')
 f='cpw.mods.fml.common.'
 runtime='@java.lang.annotation.Retention(java.lang.annotation.RetentionPolicy.RUNTIME) '
 src(f+'Mod',runtime+'@interface Mod {String modid(); String name(); String version(); String acceptableRemoteVersions(); public '+runtime+'@interface EventHandler {}}')
 for name in ['FMLServerStartedEvent','FMLServerStoppingEvent']: src(f+'event.'+name,'class '+name+' {}')
 src(f+'eventhandler.SubscribeEvent',runtime+'@interface SubscribeEvent {}')
 src(f+'eventhandler.EventBus','class EventBus { public void register(Object o){} public void unregister(Object o){} }')
 src(f+'FMLCommonHandler','class FMLCommonHandler {public static FMLCommonHandler instance(){return new FMLCommonHandler();} public cpw.mods.fml.common.eventhandler.EventBus bus(){return new cpw.mods.fml.common.eventhandler.EventBus();}}')
 src(f+'gameevent.TickEvent','class TickEvent {public enum Phase {START,END} public Phase phase=Phase.END; public static class ServerTickEvent extends TickEvent {}}')
 src('appeng.api.storage.data.IAEStack','interface IAEStack {String getDisplayName();}')
 src('appeng.hooks.CraftingNotificationManager','class CraftingNotificationManager {public static java.util.List<Object> notificationMaps=new java.util.ArrayList<>();}')
 shutil.copy(root/'FollowBridge.java','.')
 shutil.copy(root/'Smoke.java','.')
 compiler=['javac'] if shutil.which('javac') else ['java','-m','jdk.compiler/com.sun.tools.javac.Main']
 subprocess.run(compiler+['-source','8','-target','8','-encoding','UTF-8','-d','.',*map(str,pathlib.Path('.').rglob('*.java'))],check=True)
 # Load the packaged class first, never the loose compiler output.
 jar=root/'LocalFollow-1.1.1.jar'
 with zipfile.ZipFile(jar,'w',zipfile.ZIP_DEFLATED) as z:
    z.writestr(zipfile.ZipInfo('local/follow/FollowBridge.class'),pathlib.Path('local/follow/FollowBridge.class').read_bytes(),compress_type=zipfile.ZIP_DEFLATED)
 pathlib.Path('local/follow/FollowBridge.class').unlink()
 if len(sys.argv)>1: jar=root/sys.argv[1]
 subprocess.run(['java','-ea','-cp',str(jar)+os.pathsep+'.','local.follow.Smoke'],check=True)
