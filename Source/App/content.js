// Selected-ASIN product content. Keep unrelated carousels and reviews out.
fields => {
  const want=k=>fields.includes(k)
  const any=(...keys)=>keys.some(want)
  const pick=obj=>Object.fromEntries(Object.entries(obj).filter(([k])=>want(k)||k==='Sold by'||k==='PDP Title'||(k==='_image'&&want('Main Image Change Status'))))
  const all = s=>[...document.querySelectorAll(s)]
  const clean = s=>(s||'').replace(/[\u200B-\u200F]/g,'').replace(/\s+/g,' ').trim()
  const visible = e=>e && e.getClientRects().length>0 && getComputedStyle(e).visibility!=='hidden'
  const exists = s=>all(s).some(visible)
  const image = any("Image Count","Main Image Change Status") ? document.querySelector('#landingImage, #imgTagWrapperId img, #main-image'):null
  const asset = image?.getAttribute('data-old-hires') || image?.currentSrc || image?.src || ''
  const id = asset.match(/\/images\/I\/([^./?]+)/i)?.[1] || ''
  const tiles=any("Image Count","Video Count")?all('#altImages li.imageThumbnail:not(.videoThumbnail):not(.spinThumbnail), #altImages li.variant-MAIN').filter(e=>e.querySelector('img') && !/360|spin|video/i.test(e.className)):[]
  const images = new Set(tiles.map(e=>e.className.match(/\bvariant-([\w-]+)/)?.[1] || e.querySelector('img').src)).size
  const video=want("Video Count")?all('#altImages .videoThumbnail,#altImages .videoBlockIngress,#videoCount, #imageBlock .videoCount').find(visible):null
  const videoLabel=clean(video?.innerText || video?.getAttribute('aria-label') || video?.querySelector('img')?.alt)
  const videos=videoLabel.match(/([\d,]+)\s*videos?/i)?.[1]?.replaceAll(',','')
  // Product Facts and apparel templates can move the list to a separate expander.
  const validBullet=e=>!e.closest('.aok-hidden,.a-hidden,[hidden],.a-expander-prompt') && visible(e) &&
    clean(e.innerText) && !/^(see more|show more|report an issue|make sure this fits|see less)/i.test(clean(e.innerText))
  const features=want("Bullet Point Count")?all('#feature-bullets, #featurebullets_feature_div, #productFactsDesktopExpander, #productFactsDesktop_feature_div, #productOverview_feature_div, #productFactsDesktop'):[]
  let bullets=[]
  for (const block of features) {
    let lists=[...block.querySelectorAll('ul.a-unordered-list, ul.a-vertical, ul.a-list-item, ul')]
    if (!block.matches('#feature-bullets,#featurebullets_feature_div,#productFactsDesktopExpander')) {
      const label=[...block.querySelectorAll('h1,h2,h3,h4,h5,span,b,strong')].find(e=>/^about this item$/i.test(clean(e.innerText)))
      if(!label) continue
      lists=lists.filter(e=>(label.compareDocumentPosition(e)&Node.DOCUMENT_POSITION_FOLLOWING) && visible(e))
    }
    for (const list of lists) {
      const rows=[...list.querySelectorAll(':scope > li')].filter(validBullet)
      if(rows.length){bullets=rows;break}
    }
    if (bullets.length) break
  }
  if (want("Bullet Point Count") && !bullets.length) {
    const group=all('#productFactsDesktopExpander, #productFactsDesktop_feature_div .product-facts-detail, #productFactsDesktop_feature_div .a-expander-content').find(e=>visible(e)&&e.querySelector('.a-list-item'))
    if(group) bullets=[...group.querySelectorAll('.a-list-item')].filter(validBullet)
  }
  const premium=any("A+ Content Status","Premium A+ Content Status")&&exists('#aplus_feature_div .aplus-premium,#aplus_feature_div [class*="premium-module-"],#aplus .aplus-premium, #aplus .premium-module')
  const brand=want("Brand Story Status")&&exists('#aplusBrandStory_feature_div .aplus-module,.aplus-brand-story-hero,.aplus-brand-story-card,[class*="brand-story-hero-"]')
  const aplus=premium||want("A+ Content Status")&&all('#aplus_feature_div .aplus-module,#aplus_feature_div .aplus-v2,#aplus .aplus-module,#aplus .aplus-standard,#aplus_feature_div .aplus-v3').some(e=>visible(e)&&!e.closest('#aplusBrandStory_feature_div')&&!/brand-story/i.test(e.className)&&(e.querySelector('img,video')||clean(e.innerText)))
  return pick({
    'Image Count':images || (id && visible(image) ? 1:null),
    'Video Count':videos?Number(videos):video?(/multiple-videos/.test(video.className)?null:1):(images?0:null),
    'Bullet Point Count':bullets.length|| (exists('#feature-bullets')?0:null),
    'A+ Content Status':aplus?'Yes':'Not detected',
    'Premium A+ Content Status':premium?'Yes':'Not detected',
    'Brand Story Status':brand?'Yes':'Not detected',
    '_image':id
  })
}
