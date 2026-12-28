// Extract visible Amazon listing attributes across regional stores. Never select a carousel price.
fields => {
  const want=k=>fields.includes(k)
  const any=(...keys)=>keys.some(want)
  const pick=obj=>Object.fromEntries(Object.entries(obj).filter(([k])=>want(k)||k==='Sold by'||k==='PDP Title'||(k==='_image'&&want('Main Image Change Status'))))
  const all=(s, root=document)=>[...root.querySelectorAll(s)]
  const visible=e=>e && e.getClientRects().length && getComputedStyle(e).visibility!=='hidden'
  const clean=x=>(x||'').replace(/[\u200b-\u200f]/g,'').replace(/\s+/g,' ').trim()
  const text=e=>clean(e?.innerText ?? e?.textContent)
  const first=(...ss)=>ss.map(s=>all(s).find(visible)).find(Boolean)
  const val=(...ss)=>text(first(...ss))
  const match=(str,re)=>str.match(re)?.[1]||''
  const digits=x=>clean(x).replace(/[\u0660-\u0669]/g,c=>String(c.charCodeAt(0)-0x660)).replace(/[\u06f0-\u06f9]/g,c=>String(c.charCodeAt(0)-0x6f0))
  const money=x=>{
    let raw=digits(x).replace(/\u066b/g,'.').replace(/\u066c/g,',').match(/\d[\d\s.,']*/)?.[0]
    if(!raw)return null
    raw=raw.replace(/[\s']/g,'')
    const dot=raw.lastIndexOf('.'),comma=raw.lastIndexOf(',')
    const last=Math.max(dot,comma),tail=last<0?0:raw.length-last-1
    const decimal=last>=0&&(dot>=0&&comma>=0||tail===1||tail===2)
    const value=decimal?raw.slice(0,last).replace(/[.,]/g,'')+'.'+raw.slice(last+1):raw.replace(/[.,]/g,'')
    return /^\d+(?:\.\d+)?$/.test(value)?Number(value):null
  }
  const priceOf=e=>{
    if(!e) return null
    const hidden=e.querySelector('.a-offscreen')
    if (hidden && money(hidden.textContent)!=null) return money(hidden.textContent)
    const w=e.querySelector('.a-price-whole'), f=e.querySelector('.a-price-fraction')
    if(w){const whole=digits(text(w)).replace(/\D/g,''),fraction=f?digits(text(f)).replace(/\D/g,''):'';if(whole)return Number(whole+(fraction?'.'+fraction:''))}
    return money(text(e))
  }
  const roots=['#corePriceDisplay_desktop_feature_div','#corePrice_feature_div','#apex_desktop','#price','#desktop_buybox']
  const scope=sel=>roots.map(r=>r+' '+sel)
  const needRef=any('Strikethrough','Crossed Price','Reference Type','Savings')
  const priceNode=(needRef||want('PDP Price'))&&first(...scope('.priceToPay:not(.a-text-price)'),...scope('.a-price:not(.a-text-price):not([data-a-strike="true"]):not(.a-size-small)'), '#priceblock_dealprice','#priceblock_ourprice','#price_inside_buybox','#newBuyBoxPrice')
  const price=priceOf(priceNode)
  // Unit prices may use a-text-price without a strikethrough.
  const struck=e=>e.matches('[data-a-strike="true"],del,s,.a-text-strike') ||
    [e,e.parentElement,...all('span',e)].some(x=>visible(x) && getComputedStyle(x).textDecorationLine.includes('line-through'))
  const crossed=needRef?roots.flatMap(root=>all(root+' :is(.a-price[data-a-strike="true"],.a-price.a-text-price,.a-text-strike,del,s)'))
    .find(e=>visible(e) && struck(e) && priceOf(e)!=null && (price==null || priceOf(e)>price)):null
  const old=priceOf(crossed)
  const ref=match(text(crossed?.closest('.basisPrice')||crossed?.parentElement),/(List Price|Typical Price|Was Price|Original Price|Regular Price|Was)\b/i)
  const link=first('#sellerProfileTriggerId','#merchantInfoFeature_feature_div a[href*="seller="]','#merchant-info a[href*="seller="]')
  const seller=text(link)||val('#merchantInfoFeature_feature_div .offer-display-feature-text-message','#tabular-buybox .tabular-buybox-text[tabular-attribute-name="Sold by"]')
  const sellerID=want('Seller ID')?(link?.href?new URL(link.href).searchParams.get('seller'):''):''
  const rating=want('Stars')?(val('#acrPopover .a-icon-alt','#averageCustomerReviews .a-icon-alt','#acrPopover')||document.querySelector('#acrPopover')?.title||''):''
  const star=digits(rating).match(/5つ星のうち\s*([0-5](?:[.,]\d+)?)/)?.[1]||digits(rating).match(/([0-5](?:[.,]\d+)?)/)?.[1]||''
  const reviews=want('Ratings')?(val('#acrCustomerReviewText','#averageCustomerReviews a[href*="customerReviews"]')):''
  const count=digits(reviews).match(/\d[\d\s.,]*/)?.[0]?.replace(/\D/g,'')||''
  const offerText=want('Offers')?(val('#olp_feature_div','#buybox-see-all-buying-choices','#dynamic-aod-ingress-box','#aod-ingress-link')):''
  const offers=match(offerText,/\(([\d,]+)\)\s*(?:from|new|used|offers?)|^$/i)||match(offerText,/([\d,]+)\s*(?:new|offers?|sellers?)\b/i)
  const rank=want('Best Sellers Rank')?(all('#productDetails_detailBullets_sections1 tr,#productDetails_db_sections tr,#detailBulletsWrapper_feature_div li,#productDetails_feature_div tr').map(text).find(t=>/^Best Sellers Rank/i.test(t))):''
  const variant=want('Variant')?([...new Set(all('#twister .selection, #twister_feature_div .selection, #twister-plus-inline-twister .selection, [id^="inline-twister-expanded-dimension-text-"]').filter(visible).map(text))].filter(Boolean).join(' | ')):''
  const coupon=want('Coupon')?(val('#couponFeature .couponLabelText','[id^="couponText"]','#couponFeature','#couponBadge_feature_div','#vpcButton')):''
  const badge=want('Badge')?(['#acBadge_feature_div','#zeitgeistBadge_feature_div','#badge_feature_div','#acBadge_feature_div .a-badge-text'].map(s=>val(s)).find(t=>t && !t.startsWith('{'))||''):''
  return pick({
   'Sold by':seller, 'Seller ID':sellerID,
   'PDP Price':price, 'Strikethrough':crossed?'Showing':price!=null?'Not Showing':'',
   'Crossed Price':old, 'Reference Type':ref,
   'Savings':old && price!=null && price<=old?Number((1-price/old).toFixed(5)):null,
   'Coupon':coupon.slice(0,250), 'Deal':want('Deal')&&val('#dealBadge_feature_div','#dealBadge_feature_div .a-badge-text','#dealBadge','#promoPriceBlockMessage_feature_div','.savingPriceOverride').slice(0,250),
   'Ships from':want('Ships from')&&val('#fulfillerInfoFeature_feature_div .offer-display-feature-text-message','#tabular-buybox .tabular-buybox-text[tabular-attribute-name="Ships from"]'),
   'Availability':want('Availability')&&val('#availability','#availability_feature_div','#outOfStock'),
   'Delivery':want('Delivery')&&val('#mir-layout-DELIVERY_BLOCK-slot-PRIMARY_DELIVERY_MESSAGE_LARGE','#deliveryBlockMessage','#delivery-message','#ddmDeliveryMessage').slice(0,300),
   'Offers':offers?Number(offers.replaceAll(',','')):null,
   'Stars':Number(star.replace(',','.'))||null,
   'Ratings':count?Number(count.replaceAll(',','')):null,
   'Bought in Past Month':want('Bought in Past Month')&&val('#socialProofingAsinFaceout_feature_div','#social-proofing-faceout-title-tk_bought').slice(0,120),
   'Best Sellers Rank':clean(rank).replace(/^Best Sellers Rank\s*:?\s*/i,'').slice(0,550),
   'Badge':badge, 'Brand':want('Brand')&&val('#productOverview_feature_div .po-brand .po-break-word','#bylineInfo').replace(/^Visit the (.*) Store$/i,'$1').replace(/^Brand:\s*/i,''),
   'Variant':variant,'PDP Title':val('#productTitle')
  })
}
