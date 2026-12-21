local prefix = ARGV[1]
local count = tonumber(ARGV[2])
local hash = ARGV[3]
local saved = 0

for i = 0, count - 1 do
    local id = prefix .. string.format('%08x', i)
    local key = 'comments:captcha:' .. id

    if redis.call('SET', key, hash, 'EX', 300, 'NX') then
        saved = saved + 1
    end
end

return saved
