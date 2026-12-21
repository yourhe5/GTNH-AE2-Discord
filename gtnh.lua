-- OpenOS, GTNH 2.9. Read only. No Discord credentials or external network calls.
local c,term,event=require("component"),require("term"),require("event")
local gpu=c.gpu
local function clean(x) return tostring(x or ""):gsub("[%c]"," "):sub(1,90) end
local function whole(n) return string.format("%.0f",n) end
local prev={}
local function scan()
  local cpus=assert(c.me_interface.getCpus())
  local list,nextState={},{}
  for i,x in ipairs(cpus) do
    local key=i..":"..(x.name or "")..":"..tostring(x.storage)
    nextState[key]={idle=not x.busy}
    if x.busy then
      local ok,item,why=pcall(function() return x.cpu.finalOutput() end)
      local name=ok and type(item)=="table" and (item.label or item.displayName or item.name)
      local size=name and tonumber(item.size)
      local label=name and clean(name) or (why=="No crafting monitor" and "No Crafting Monitor" or "Item unavailable")
      if size and size>0 then
        local old=prev[key]
        local initial
        if old and old.idle then initial=size
        elseif old and old.label==label and old.left and size<=old.left then initial=old.initial end
        nextState[key]={initial=initial,label=label,left=size}
        if initial then
          label=label.."  ~"..whole(initial-size).."/"..whole(initial).." ("..math.floor(100*(initial-size)/initial).."%)"
        else label=label.."  left "..whole(size) end
      end
      list[#list+1]="CPU "..i.."  "..label
    end
  end
  prev=nextState
  return #cpus,list
end
local function update()
  local good,total,jobs=pcall(scan)
  if not good then total,jobs=-1,{} prev={} end
  local data={"GTNH2",tostring(total)}
  for i=1,5 do data[#data+1]="-" end -- reserved GTNH2 fields
  for _,s in ipairs(jobs) do data[#data+1]=s end
  data[#data+1]="END"
  local file,err=io.open("/gtnh-status.txt","w")
  if file then
    -- OpenOS close() returns no value on success. Flush explicitly to catch I/O errors.
    local saved,why=file:write(table.concat(data,"\n").."\n")
    if saved then saved,why=file:flush() end
    local closed,closeErr=file:close()
    if not saved then err=why or "Write failed"
    elseif closed==false or closeErr then err=closeErr or "Close failed" end
  else
    err=err or "Open failed"
  end
  local w,h=gpu.getResolution()
  local function row(y,s,color)
    if y>h then return end
    gpu.setForeground(color or 0xE6EBF5)
    gpu.fill(1,y,w,1," ")
    gpu.set(2,y,s:sub(1,w-2))
  end
  row(1,"GTNH   /   AE2 CRAFTING      "..os.date("%H:%M:%S"),0xF8CB57)
  row(3,good and ("AE2   "..#jobs.." / "..total.." CPUs busy") or "Check ME Interface",0x79BDFF)
  for y=4,math.min(h-1,40) do row(y,jobs[y-3] or "") end
  row(h,err and ("Disk error: "..err) or "gtnh-status.txt   /   Ctrl+C to stop",err and 0xFF6655 or 0x9BABB9)
  gpu.setForeground(0xFFFFFF)
end
term.clear()
repeat
  local ok,err=pcall(update)
  if not ok then print(tostring(err)) end
until event.pull(10,"interrupted")
gpu.setForeground(0xFFFFFF)
term.clear()
