package local.follow;
import java.util.*;
import java.nio.file.*;
import static appeng.hooks.CraftingNotificationManager.notificationMaps;
public class Smoke implements appeng.api.storage.data.IAEStack {
    public String getDisplayName(){return "Circuit";}
    public long getOutputsCount(){return 64;}
    public long getElapsedTime(){return 123000000000L;}
    public Smoke getFinalOutput(){return this;}
    public static void main(String[] args) throws Exception {
        Files.createDirectories(Paths.get("config"));
        Files.write(Paths.get("config/ae2-follow-player.txt"),"Alex".getBytes("UTF-8"));
        Map<String,List<Smoke>> m=new HashMap<>();
        notificationMaps.add(m);
        List<Smoke> jobs=new ArrayList<>();
        jobs.add(new Smoke());
        m.put("Alex",jobs);
        FollowBridge bridge=new FollowBridge();
        bridge.start(null);
        m.put("Other",Arrays.asList(new Smoke()));
        bridge.poll(false);
        Path out=Paths.get("logs/ae2-follow-Alex.log");
        assert Files.size(out)==0;
        jobs.add(new Smoke()); jobs.add(new Smoke());
        bridge.poll(false); bridge.poll(false);
        assert Files.readAllLines(out).size()==2 && jobs.size()==3;
        assert Files.readAllLines(out).get(0).equals("[CHAT] Crafting of 64 * Circuit finished in 00:02:03.");
        m.remove("Alex"); bridge.poll(false);
        m.put("Alex",Arrays.asList(new Smoke()));
        bridge.poll(false);
        notificationMaps.clear(); bridge.poll(false);
        Map<String,List<Smoke>> loaded=new HashMap<>();
        loaded.put("Alex",new ArrayList<>(Arrays.asList(new Smoke(),new Smoke())));
        notificationMaps.add(loaded);
        bridge.poll(false);
        assert Files.readAllLines(out).size()==3;
        loaded.get("Alex").add(new Smoke());
        bridge.poll(false);
        bridge.stop(null);
        assert Files.readAllLines(Paths.get(out+".status")).get(0).equals("STOPPED");
        bridge.start(null); bridge.poll(false); bridge.stop(null);
        assert Files.readAllLines(out).size()==4;
        System.out.println("PASS baseline, player filter, repeated jobs, no mutation, login reset, chunk reload, restart and health");
    }
}
