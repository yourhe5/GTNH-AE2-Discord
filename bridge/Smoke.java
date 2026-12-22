package local.follow;
import java.util.*;
import cpw.mods.fml.common.Mod;
import cpw.mods.fml.common.event.*;
import cpw.mods.fml.common.eventhandler.SubscribeEvent;
import cpw.mods.fml.common.gameevent.TickEvent;
import java.lang.reflect.Method;
import java.nio.file.*;
import static appeng.hooks.CraftingNotificationManager.notificationMaps;
public class Smoke implements appeng.api.storage.data.IAEStack {
    public String getDisplayName(){return "Circuit";}
    public long getOutputsCount(){return 64;}
    public long getElapsedTime(){return 123000000000L;}
    public Smoke getFinalOutput(){return this;}
    // Exercise the runtime annotations used by FMLModContainer and EventBus.
    private static void fire(FollowBridge mod,Object event) throws Exception {
        int found=0;
        for(Method m: mod.getClass().getMethods()) {
            if(m.getParameterCount()!=1 || m.getParameterTypes()[0]!=event.getClass())continue;
            if(event instanceof TickEvent ? m.isAnnotationPresent(SubscribeEvent.class)
                    : m.isAnnotationPresent(Mod.EventHandler.class)){
                m.invoke(mod,event);
                found++;
            }
        }
        if(found!=1)throw new AssertionError("Expected one runtime handler for "+event.getClass()+", found "+found);
    }
    public static void main(String[] args) throws Exception {
        Files.createDirectories(Paths.get("config"));
        Files.write(Paths.get("config/ae2-follow-player.txt"),"Alex".getBytes("UTF-8"));
        Map<String,List<Smoke>> m=new HashMap<>();
        notificationMaps.add(m);
        List<Smoke> jobs=new ArrayList<>();
        jobs.add(new Smoke());
        m.put("Alex",jobs);
        FollowBridge bridge=new FollowBridge();
        fire(bridge,new FMLServerStartedEvent());
        assert FollowBridge.class.isAnnotationPresent(Mod.class);
        assert FollowBridge.class.getAnnotation(Mod.class).acceptableRemoteVersions().equals("*");
        assert Files.readAllLines(Paths.get("logs/ae2-follow-Alex.log.status")).get(0).equals("STARTING");
        fire(bridge,new TickEvent.ServerTickEvent());
        assert Files.readAllLines(Paths.get("logs/ae2-follow-Alex.log.status")).get(0).equals("READY");
        m.put("Other",Arrays.asList(new Smoke()));
        fire(bridge,new TickEvent.ServerTickEvent());
        Path out=Paths.get("logs/ae2-follow-Alex.log");
        assert Files.size(out)==0;
        jobs.add(new Smoke()); jobs.add(new Smoke());
        fire(bridge,new TickEvent.ServerTickEvent()); fire(bridge,new TickEvent.ServerTickEvent());
        assert Files.readAllLines(out).size()==2 && jobs.size()==3;
        assert Files.readAllLines(out).get(0).equals("[CHAT] Crafting of 64 * Circuit finished in 00:02:03.");
        m.remove("Alex"); fire(bridge,new TickEvent.ServerTickEvent());
        m.put("Alex",Arrays.asList(new Smoke()));
        fire(bridge,new TickEvent.ServerTickEvent());
        notificationMaps.clear(); fire(bridge,new TickEvent.ServerTickEvent());
        Map<String,List<Smoke>> loaded=new HashMap<>();
        loaded.put("Alex",new ArrayList<>(Arrays.asList(new Smoke(),new Smoke())));
        notificationMaps.add(loaded);
        fire(bridge,new TickEvent.ServerTickEvent());
        assert Files.readAllLines(out).size()==3;
        loaded.get("Alex").add(new Smoke());
        fire(bridge,new TickEvent.ServerTickEvent());
        fire(bridge,new FMLServerStoppingEvent());
        assert Files.readAllLines(Paths.get(out+".status")).get(0).equals("STOPPED");
        fire(bridge,new FMLServerStartedEvent()); fire(bridge,new TickEvent.ServerTickEvent()); fire(bridge,new FMLServerStoppingEvent());
        assert Files.readAllLines(out).size()==4;
        System.out.println("PASS packaged JAR reflection, heartbeat, baseline, player filter, repeated jobs, no mutation, login reset, chunk reload, restart and health");
    }
}
