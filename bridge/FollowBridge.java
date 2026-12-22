package local.follow;

import cpw.mods.fml.common.FMLCommonHandler;
import cpw.mods.fml.common.Mod;
import cpw.mods.fml.common.event.FMLServerStartedEvent;
import cpw.mods.fml.common.event.FMLServerStoppingEvent;
import cpw.mods.fml.common.eventhandler.SubscribeEvent;
import cpw.mods.fml.common.gameevent.TickEvent;
import java.lang.reflect.Field;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.util.*;

@Mod(modid="localfollowbridge", name="Local AE2 Follow", version="1.1.1", acceptableRemoteVersions="*")
public final class FollowBridge {
    private final Path config = Paths.get("config", "ae2-follow-player.txt");
    private String player;
    private Path output;
    private Field maps;
    private Path status;
    private long nextPulse;
    private final Set<Object> attached = Collections.newSetFromMap(new IdentityHashMap<Object,Boolean>());
    private final Set<Object> seen = Collections.newSetFromMap(new IdentityHashMap<Object,Boolean>());
    private void pulse(String state) throws java.io.IOException {
        Files.write(status, (state + "\n").getBytes(StandardCharsets.UTF_8));
        nextPulse = System.nanoTime() + 15000000000L;
    }
    private boolean registered, warned;
    // AE2 appends to a per-player list, then removes that list at login.
    private IdentityHashMap<List<?>,Integer> cursors = new IdentityHashMap<>();

    @Mod.EventHandler public void start(FMLServerStartedEvent event) {
        try {
            if (!Files.exists(config)) Files.createFile(config);
            player = new String(Files.readAllBytes(config), StandardCharsets.UTF_8).replace("\uFEFF","").trim();
            if (!player.matches("[a-zA-Z0-9_]{1,16}")) {
                System.err.println("[LocalFollow] Set one Minecraft username in " + config + " and restart.");
                return;
            }
            maps = Class.forName("appeng.hooks.CraftingNotificationManager").getDeclaredField("notificationMaps");
            maps.setAccessible(true);
            output = Paths.get("logs", "ae2-follow-" + player + ".log");
            Files.createDirectories(output.getParent());
            if (!Files.exists(output)) Files.createFile(output);
            status = output.resolveSibling(output.getFileName() + ".status");
            poll(true);
            FMLCommonHandler.instance().bus().register(this);
            registered = true;
            pulse("STARTING");
            nextPulse = System.nanoTime();
            System.out.println("[LocalFollow] 1.1.1 registered, waiting for the first server tick.");
        } catch (Exception e) { warn(e); }
    }
    @Mod.EventHandler public void stop(FMLServerStoppingEvent event) {
        if (registered) FMLCommonHandler.instance().bus().unregister(this);
        if (registered) {
            try { poll(false); pulse("STOPPED"); } catch (Exception e) { warn(e); }
        }
        registered = false;
        attached.clear();
        seen.clear();
        cursors.clear();
        warned = false;
    }
    private void warn(Exception e) {
        if (!warned) System.err.println("[LocalFollow] Check AE2 version and file access: " + e.getClass().getSimpleName());
        if (!warned && status != null) try { pulse("ERROR"); } catch (java.io.IOException ignored) {}
        warned = true;
    }
    @SubscribeEvent public void tick(TickEvent.ServerTickEvent event) {
        if (event.phase != TickEvent.Phase.END) return;
        if (System.nanoTime() - nextPulse >= 0) {
            nextPulse = System.nanoTime() + 15000000000L;
            try { pulse(warned ? "ERROR" : "READY"); } catch (Exception e) { warn(e); }
        }
        try { poll(false); } catch (Exception e) { warn(e); }
    }
    private IdentityHashMap<List<?>,Integer> spare = new IdentityHashMap<>();
    void poll(boolean baseline) throws Exception {
        IdentityHashMap<List<?>,Integer> next = spare;
        next.clear();
        seen.clear();
        for (Object map : (List<?>)maps.get(null)) {
            // A freshly attached CPU may contain notifications restored from NBT.
            seen.add(map);
            List<?> list = (List<?>)((Map<?,?>)map).get(player);
            if (list == null || next.containsKey(list)) continue;
            int n = list.size();
            int i = baseline || !attached.contains(map) ? n : cursors.getOrDefault(list, 0);
            i = Math.min(i,n);
            for (; i < n; i++) {
                try {
                    String line = format(list.get(i));
                    if (line != null) Files.write(output, line.getBytes(StandardCharsets.UTF_8),
                        StandardOpenOption.CREATE, StandardOpenOption.APPEND);
                } catch (java.io.IOException e) { warn(e); break; }
                  catch (ReflectiveOperationException | RuntimeException e) { warn(e); }
            }
            next.put(list, i);
        }
        attached.clear();
        attached.addAll(seen);
        spare = cursors;
        cursors = next;
    }
    static String format(Object notification) throws ReflectiveOperationException {
        Class<?> type = notification.getClass();
        Object stack = type.getMethod("getFinalOutput").invoke(notification);
        long count = (Long)type.getMethod("getOutputsCount").invoke(notification);
        long seconds = (Long)type.getMethod("getElapsedTime").invoke(notification) / 1000000000L;
        String name = (String)Class.forName("appeng.api.storage.data.IAEStack").getMethod("getDisplayName").invoke(stack);
        if (name == null || count <= 0 || seconds < 0) return null;
        name = name.replaceAll("(?i)§[0-9a-fklmnor]","").trim();
        if (name.isEmpty() || name.length()>400 || name.matches("(?s).*[\\p{Cntrl}\\u2028\\u2029].*")) return null;
        return String.format(Locale.ROOT,"[CHAT] Crafting of %d * %s finished in %02d:%02d:%02d.%n",
                count, name, seconds/3600, seconds/60%60, seconds%60);
    }
}
