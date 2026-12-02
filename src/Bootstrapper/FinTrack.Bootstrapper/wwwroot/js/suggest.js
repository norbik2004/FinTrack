document.querySelectorAll("[data-suggest]").forEach((input) => {
  const field = input.closest(".suggest-field") || input.parentElement
  const list = field?.querySelector(".suggest-list")
  const url = input.dataset.suggestUrl
  const favoritesUrl = input.dataset.suggestFavoritesUrl
  if (!list || !url) {
    return
  }

  let timer = 0
  let favorites = null
  const shouldSubmit = input.dataset.suggestSubmit === "true"

  const close = () => {
    list.hidden = true
    input.setAttribute("aria-expanded", "false")
  }

  const choose = (symbol) => {
    input.value = symbol
    close()
    input.dispatchEvent(new Event("change", { bubbles: true }))
    if (shouldSubmit) {
      input.form?.requestSubmit()
    }
  }

  const render = (items) => {
    list.replaceChildren()
    if (!items.length) {
      close()
      return
    }

    items.forEach((item) => {
      const option = document.createElement("li")
      option.setAttribute("role", "option")
      option.tabIndex = 0
      const label = item.favorite ? `★ ${item.symbol} · ${item.name}` : `${item.symbol} · ${item.name}`
      option.textContent = label
      if (item.favorite) {
        option.classList.add("suggest-favorite")
      }
      option.addEventListener("click", () => choose(item.symbol))
      option.addEventListener("keydown", (event) => {
        if (event.key === "Enter") {
          choose(item.symbol)
        }
      })
      list.append(option)
    })
    list.hidden = false
    input.setAttribute("aria-expanded", "true")
  }

  const loadFavorites = async () => {
    if (!favoritesUrl) {
      return []
    }

    if (favorites) {
      return favorites
    }

    try {
      const response = await fetch(favoritesUrl)
      if (!response.ok) {
        favorites = []
        return favorites
      }

      favorites = (await response.json()).map((item) => ({
        symbol: item.symbol,
        name: item.name,
        favorite: true,
      }))
    } catch {
      favorites = []
    }

    return favorites
  }

  const filterFavorites = (items, query) => {
    if (!query) {
      return items
    }

    const term = query.toUpperCase()
    return items.filter(
      (item) =>
        item.symbol.toUpperCase().includes(term) ||
        (item.name || "").toUpperCase().includes(term)
    )
  }

  const mergeSuggestions = (favoriteItems, searchItems) => {
    const seen = new Set(favoriteItems.map((item) => item.symbol.toUpperCase()))
    const rest = searchItems
      .filter((item) => !seen.has(String(item.symbol).toUpperCase()))
      .map((item) => ({
        symbol: item.symbol,
        name: item.name,
        favorite: false,
      }))
    return [...favoriteItems, ...rest]
  }

  const showSuggestions = async (query) => {
    const favoriteItems = filterFavorites(await loadFavorites(), query)
    if (!query) {
      render(favoriteItems)
      return
    }

    try {
      const response = await fetch(`${url}?q=${encodeURIComponent(query)}`)
      if (!response.ok) {
        render(favoriteItems)
        return
      }

      render(mergeSuggestions(favoriteItems, await response.json()))
    } catch {
      render(favoriteItems)
    }
  }

  input.addEventListener("focus", () => {
    window.clearTimeout(timer)
    timer = window.setTimeout(() => showSuggestions(input.value.trim()), 0)
  })

  input.addEventListener("input", () => {
    window.clearTimeout(timer)
    const query = input.value.trim()
    timer = window.setTimeout(() => showSuggestions(query), 200)
  })

  document.addEventListener("click", (event) => {
    if (!field.contains(event.target)) {
      close()
    }
  })
})
