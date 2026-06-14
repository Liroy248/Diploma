function GenerateTag(t) {
    let item = document.createElement(`${t.tag ? t.tag : `div`}`)
    if (t.class) item.className = t.class
    if (t.attr) {
        if (Array.isArray(t.attr) && t.attr.length > 0) {
            for (let a of t.attr)
                item.setAttribute(`${a.name}`, `${a.val}`)
        }
        else if (typeof t.attr == "object") {
            for (key in t.attr)
                item.setAttribute(`${key}`, `${t.attr[key]}`)
        }
    }
    if (t.value != null && t.value.toString().length > 0) item.value = t.value
    if (t.label != null && t.label.toString().length) item.label = t.label
    if (t.id != null && t.id.toString().length > 0) item.id = t.id
    if (t.name != null && t.name.toString().length > 0) item.setAttribute("name", t.name)
    if (t.href != null && t.href.toString().length > 0) item.href = t.href
    if (t.placeholder != null && t.placeholder.toString().length > 0) item.placeholder = t.placeholder
    if (t.disabled != null) item.disabled = t.disabled
    if (t.hidden != null) item.hidden = t.hidden
    if (t.selected != null) item.selected = t.selected
    if (t.autocomplete != null) item.autocomplete = t.autocomplete ? "on" : "off"
    if (t.checked != null && t.checked) item.setAttribute("checked", "true")
    if (t.textC) item.textContent = t.textC
    if (t.innerH) item.innerHTML += t.innerH
    if (t.rows != null) item.rows = t.rows

    if (t.prCh) item.prepend(t.prCh)
    if (t.appCh) item.appendChild(t.appCh)

    if (t.icon) {
        if (Array.isArray(t.icon) && t.icon.length > 0) {
            for (let i of t.icon) {
                let icon = document.createElement("i")
                icon.className = i
                if (t.iconpos && t.iconpos == "start") {
                    item.prepend(icon)
                }
                else {
                    item.appendChild(icon)
                }
            }
        }
        else if (typeof t.icon == "string") {
            let icon = document.createElement("i")
            icon.className = t.icon
            if (t.iconpos && t.iconpos == "start") {
                item.prepend(icon)
            }
            else {
                item.appendChild(icon)
            }
        }
    }

    return item
}